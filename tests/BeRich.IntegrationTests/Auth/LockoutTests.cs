using System.Net;
using System.Text.Json;

using BeRich.IntegrationTests.Database;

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
