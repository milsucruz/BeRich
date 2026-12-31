using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using BeRich.Infrastructure.Common.Identity;
using BeRich.IntegrationTests.Common;
using BeRich.IntegrationTests.Database;

using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;

namespace BeRich.IntegrationTests.Auth;

public sealed class LockoutTests(MigratedPostgresDatabase database) : AuthTestBase(database)
{
    private const string _wrongPassword = "wrong password here";

    // Criterion 6, B10: after 5 failures in a row, even the correct password gets auth.invalid_credentials.
    [Fact]
    public async Task Five_failures_in_a_row_lock_access_even_with_the_correct_password()
    {
        await UserCommand.CreateUserAsync(Database);
        using AuthClient client = StartApi().CreateClient();

        for (int attempt = 1; attempt <= 5; attempt++)
        {
            using HttpResponseMessage failure = await client.LoginAsync(UserCommand.Email, _wrongPassword);
            Assert.Equal(HttpStatusCode.Unauthorized, failure.StatusCode);
        }

        using HttpResponseMessage login = await client.LoginAsync(UserCommand.Email, UserCommand.Password);

        Assert.Equal(HttpStatusCode.Unauthorized, login.StatusCode);
        Assert.Equal("auth.invalid_credentials", await AuthClient.ProblemCodeAsync(login));
        Assert.False(AuthClient.SetsSessionCookie(login));
    }

    // B10: a wrong 2FA code is a failure too; five of them lock access even with the right code.
    [Fact]
    public async Task Five_wrong_2fa_codes_lock_access_even_with_the_correct_code()
    {
        await UserCommand.CreateUserAsync(Database);
        string key = await UserCommand.EnableTwoFactorAsync(Database);
        using AuthClient client = StartApi().CreateClient();

        for (int attempt = 1; attempt <= 5; attempt++)
        {
            using HttpResponseMessage failure = await client.LoginAsync(UserCommand.Email, UserCommand.Password, Totp.WrongCode(key, DateTimeOffset.UtcNow));
            Assert.Equal(HttpStatusCode.Unauthorized, failure.StatusCode);
        }

        using HttpResponseMessage login = await client.LoginAsync(UserCommand.Email, UserCommand.Password, Totp.Code(key, DateTimeOffset.UtcNow));

        Assert.Equal(HttpStatusCode.Unauthorized, login.StatusCode);
        Assert.Equal("auth.invalid_credentials", await AuthClient.ProblemCodeAsync(login));
        Assert.False(AuthClient.SetsSessionCookie(login));
    }

    // B10: the lock lasts 15 minutes.
    [Fact]
    public async Task Lockout_lasts_15_minutes()
    {
        await UserCommand.CreateUserAsync(Database);
        using AuthClient client = StartApi().CreateClient();

        for (int attempt = 1; attempt <= 5; attempt++)
        {
            using HttpResponseMessage failure = await client.LoginAsync(UserCommand.Email, _wrongPassword);
        }

        double minutes = await PostgresDatabase.QueryScalarAsync<double>(
            Database.SuperuserConnectionString,
            "SELECT extract(epoch FROM lockout_end - now())::float8 / 60 FROM app.users");
        Assert.InRange(minutes, 14, 15.1);
    }

    // B10: the response does not reveal whether the user exists or is locked.
    [Fact]
    public async Task Unknown_email_wrong_password_and_locked_access_get_the_same_response()
    {
        await UserCommand.CreateUserAsync(Database);
        using AuthClient client = StartApi().CreateClient();

        using HttpResponseMessage unknown = await client.LoginAsync("nobody@example.com", _wrongPassword);
        string unknownBody = await Comparable(unknown);

        using HttpResponseMessage wrong = await client.LoginAsync(UserCommand.Email, _wrongPassword);
        string wrongBody = await Comparable(wrong);

        for (int attempt = 2; attempt <= 5; attempt++)
        {
            using HttpResponseMessage failure = await client.LoginAsync(UserCommand.Email, _wrongPassword);
        }

        using HttpResponseMessage locked = await client.LoginAsync(UserCommand.Email, UserCommand.Password);
        string lockedBody = await Comparable(locked);

        Assert.Equal(HttpStatusCode.Unauthorized, unknown.StatusCode);
        Assert.Equal(unknown.StatusCode, wrong.StatusCode);
        Assert.Equal(unknown.StatusCode, locked.StatusCode);
        Assert.Contains("auth.invalid_credentials", unknownBody, StringComparison.Ordinal);
        Assert.Equal(unknownBody, wrongBody);
        Assert.Equal(unknownBody, lockedBody);
    }

    // B10, B17: attempts made at the same time count one by one, and each one is audited.
    [Fact]
    public async Task Simultaneous_wrong_passwords_lock_access()
    {
        await UserCommand.CreateUserAsync(Database);

        await AssertSimultaneousFailuresLockAsync(StartApi(), _wrongPassword, code: null, reason: "wrong_password");
    }

    // B10, B17: the same holds for wrong 2FA codes.
    [Fact]
    public async Task Simultaneous_wrong_2fa_codes_lock_access()
    {
        await UserCommand.CreateUserAsync(Database);
        string key = await UserCommand.EnableTwoFactorAsync(Database);

        await AssertSimultaneousFailuresLockAsync(StartApi(), UserCommand.Password, Totp.WrongCode(key, DateTimeOffset.UtcNow), reason: "wrong_code");
    }

    // B10, B17: hanging up does not undo an attempt that already started.
    [Fact]
    public async Task Attempt_abandoned_by_the_client_is_still_counted_and_audited()
    {
        await UserCommand.CreateUserAsync(Database);
        using var hangUp = new CancellationTokenSource();
        AuthApi api = StartApi(configureServices: services =>
            services.AddSingleton<IPasswordHasher<AppUser>>(new HangUpWhileVerifying(hangUp)));
        using AuthClient client = api.CreateClient();
        string token = await client.GetCsrfTokenAsync();
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/login")
        {
            Content = JsonContent.Create(new { email = UserCommand.Email, password = _wrongPassword }),
        };
        request.Headers.Add(AuthClient.CsrfHeader, token);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => client.Http.SendAsync(request, hangUp.Token));

        // The server goes on after the client left, so wait for it.
        int audited = 0;
        for (int wait = 0; wait < 50 && audited == 0; wait++)
        {
            await Task.Delay(100, TestContext.Current.CancellationToken);
            audited = (await AuditLogRows.ReadAsync(Database, "auth.sign_in_failed")).Count;
        }

        Assert.Equal(1, audited);
        Assert.Equal(1, await PostgresDatabase.QueryScalarAsync<int>(
            Database.SuperuserConnectionString,
            "SELECT access_failed_count FROM app.users"));
    }

    /// <summary>Makes the client give up while the server is checking the password.</summary>
    private sealed class HangUpWhileVerifying(CancellationTokenSource hangUp) : PasswordHasher<AppUser>
    {
        public override PasswordVerificationResult VerifyHashedPassword(AppUser user, string hashedPassword, string providedPassword)
        {
            hangUp.Cancel();
            Thread.Sleep(200); // lets the abort reach the server before it saves anything
            return base.VerifyHashedPassword(user, hashedPassword, providedPassword);
        }
    }

    /// <summary>Ten attempts, the most one IP can make in a minute, sent together.</summary>
    private async Task AssertSimultaneousFailuresLockAsync(AuthApi api, string password, string? code, string reason)
    {
        AuthClient[] clients = [.. Enumerable.Range(0, 10).Select(_ => api.CreateClient())];
        string[] tokens = await Task.WhenAll(clients.Select(client => client.GetCsrfTokenAsync()));

        HttpResponseMessage[] responses = await Task.WhenAll(clients.Select((client, i) =>
            Task.Run(() => client.LoginAsync(UserCommand.Email, password, code, tokens[i]), TestContext.Current.CancellationToken)));

        Assert.All(responses, response => Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode));
        Assert.True(await PostgresDatabase.QueryScalarAsync<bool>(
            Database.SuperuserConnectionString,
            "SELECT coalesce(lockout_end > now(), false) FROM app.users"));
        IReadOnlyList<AuditRow> failures = await AuditLogRows.ReadAsync(Database, "auth.sign_in_failed");
        Assert.Equal(5, failures.Count(row => row.Reason == reason));
        Assert.Equal(5, failures.Count(row => row.Reason == "locked_out"));
        Assert.Single(await AuditLogRows.ReadAsync(Database, "auth.locked_out"));

        foreach (HttpResponseMessage response in responses)
        {
            response.Dispose();
        }

        foreach (AuthClient client in clients)
        {
            client.Dispose();
        }
    }

    /// <summary>The body without traceId, which differs on every request.</summary>
    private static async Task<string> Comparable(HttpResponseMessage response)
    {
        string body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        if (response.Content.Headers.ContentType?.MediaType != "application/problem+json")
        {
            return body;
        }

        Dictionary<string, JsonElement> fields = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(body)!;
        fields.Remove("traceId");
        return JsonSerializer.Serialize(fields.OrderBy(field => field.Key, StringComparer.Ordinal).ToDictionary());
    }
}
