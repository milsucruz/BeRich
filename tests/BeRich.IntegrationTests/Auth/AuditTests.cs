using System.Net;

using BeRich.IntegrationTests.Common;
using BeRich.IntegrationTests.Database;

namespace BeRich.IntegrationTests.Auth;

/// <summary>B17: sign-in, failure, lockout, sign-out and user commands are audited, without passwords or codes.</summary>
public sealed class AuditTests(MigratedPostgresDatabase database) : AuthTestBase(database)
{
    private const string _wrongPassword = "wrong password here";
    private const string _unknownEmail = "nobody@example.com";

    // B17: a sign-in is recorded with the user as actor and entity.
    [Fact]
    public async Task Sign_in_is_audited()
    {
        await UserCommand.CreateUserAsync(Database);
        using AuthClient client = StartApi().CreateClient();

        await client.SignInAsync();

        AuditRow row = Assert.Single(await AuditLogRows.ReadAsync(Database, "auth.sign_in"));
        string userId = await UserIdAsync();
        Assert.Equal(userId, row.Actor);
        Assert.Equal("user", row.Entity);
        Assert.Equal(userId, row.EntityId);
        Assert.Equal("{}", row.Changes);
    }

    // B17: a sign-in with an unknown email is recorded as anonymous, without the typed email.
    [Fact]
    public async Task Failed_sign_in_with_an_unknown_email_is_audited_as_anonymous()
    {
        await UserCommand.CreateUserAsync(Database);
        using AuthClient client = StartApi().CreateClient();

        using HttpResponseMessage login = await client.LoginAsync(_unknownEmail, _wrongPassword);

        Assert.Equal(HttpStatusCode.Unauthorized, login.StatusCode);
        AuditRow row = Assert.Single(await AuditLogRows.ReadAsync(Database, "auth.sign_in_failed"));
        Assert.Equal("anonymous", row.Actor);
        Assert.Equal("user", row.Entity);
        Assert.Equal(string.Empty, row.EntityId);
        Assert.Equal("unknown_user", row.Reason);
        Assert.DoesNotContain(_unknownEmail, row.AllText, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(_wrongPassword, row.AllText, StringComparison.Ordinal);
    }

    // B17: a wrong password is recorded against the user.
    [Fact]
    public async Task Failed_sign_in_with_a_wrong_password_is_audited()
    {
        await UserCommand.CreateUserAsync(Database);
        using AuthClient client = StartApi().CreateClient();

        using HttpResponseMessage login = await client.LoginAsync(UserCommand.Email, _wrongPassword);

        Assert.Equal(HttpStatusCode.Unauthorized, login.StatusCode);
        AuditRow row = Assert.Single(await AuditLogRows.ReadAsync(Database, "auth.sign_in_failed"));
        string userId = await UserIdAsync();
        Assert.Equal(userId, row.Actor);
        Assert.Equal(userId, row.EntityId);
        Assert.Equal("wrong_password", row.Reason);
        Assert.DoesNotContain(_wrongPassword, row.AllText, StringComparison.Ordinal);
    }

    // B17: with 2FA, a missing code and a wrong code are recorded, without the code.
    [Fact]
    public async Task Failed_sign_in_without_code_or_with_a_wrong_code_is_audited()
    {
        await UserCommand.CreateUserAsync(Database);
        string key = await UserCommand.EnableTwoFactorAsync(Database);
        using AuthClient client = StartApi().CreateClient();
        string wrongCode = Totp.WrongCode(key, DateTimeOffset.UtcNow);

        using HttpResponseMessage withoutCode = await client.LoginAsync(UserCommand.Email, UserCommand.Password);
        using HttpResponseMessage withWrongCode = await client.LoginAsync(UserCommand.Email, UserCommand.Password, wrongCode);

        Assert.Equal(HttpStatusCode.Unauthorized, withoutCode.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, withWrongCode.StatusCode);
        IReadOnlyList<AuditRow> rows = await AuditLogRows.ReadAsync(Database, "auth.sign_in_failed");
        Assert.Equal(["code_missing", "wrong_code"], rows.Select(row => row.Reason).Order(StringComparer.Ordinal));
        Assert.All(rows, row => Assert.DoesNotContain(wrongCode, row.AllText, StringComparison.Ordinal));
        Assert.All(rows, row => Assert.DoesNotContain(key, row.AllText, StringComparison.OrdinalIgnoreCase));
    }

    // B17, B12: outside the local environment, a user without 2FA is refused and the refusal is recorded.
    [Fact]
    public async Task Sign_in_refused_for_missing_2fa_setup_is_audited()
    {
        await UserCommand.CreateUserAsync(Database);
        using AuthClient client = StartApi("Production").CreateClient();

        using HttpResponseMessage login = await client.LoginAsync(UserCommand.Email, UserCommand.Password);

        Assert.Equal(HttpStatusCode.Forbidden, login.StatusCode);
        AuditRow row = Assert.Single(await AuditLogRows.ReadAsync(Database, "auth.sign_in_failed"));
        Assert.Equal("two_factor_setup_required", row.Reason);
        Assert.Empty(await AuditLogRows.ReadAsync(Database, "auth.sign_in"));
    }

    // B17, B10: the fifth failure records the lockout, and an attempt while locked is a failure with reason locked_out.
    [Fact]
    public async Task Lockout_and_attempts_while_locked_are_audited()
    {
        await UserCommand.CreateUserAsync(Database);
        using AuthClient client = StartApi().CreateClient();

        for (int attempt = 1; attempt <= 4; attempt++)
        {
            using HttpResponseMessage failure = await client.LoginAsync(UserCommand.Email, _wrongPassword);
        }

        Assert.Empty(await AuditLogRows.ReadAsync(Database, "auth.locked_out"));

        using HttpResponseMessage fifth = await client.LoginAsync(UserCommand.Email, _wrongPassword);

        AuditRow locked = Assert.Single(await AuditLogRows.ReadAsync(Database, "auth.locked_out"));
        string userId = await UserIdAsync();
        Assert.Equal(userId, locked.Actor);
        Assert.Equal(userId, locked.EntityId);
        Assert.Equal("{}", locked.Changes);

        using HttpResponseMessage whileLocked = await client.LoginAsync(UserCommand.Email, UserCommand.Password);

        IReadOnlyList<AuditRow> failures = await AuditLogRows.ReadAsync(Database, "auth.sign_in_failed");
        Assert.Equal(5, failures.Count(row => row.Reason == "wrong_password"));
        Assert.Equal(1, failures.Count(row => row.Reason == "locked_out"));
        Assert.Single(await AuditLogRows.ReadAsync(Database, "auth.locked_out"));
        Assert.Empty(await AuditLogRows.ReadAsync(Database, "auth.sign_in"));
    }

    // B17 (details): auth.locked_out comes right after the failure that locks.
    [Fact]
    public async Task Lockout_is_recorded_after_the_failure_that_locks()
    {
        await UserCommand.CreateUserAsync(Database);
        using AuthClient client = StartApi().CreateClient();

        for (int attempt = 1; attempt <= 5; attempt++)
        {
            using HttpResponseMessage failure = await client.LoginAsync(UserCommand.Email, _wrongPassword);
        }

        IReadOnlyList<AuditRow> rows = await AuditLogRows.ReadAsync(Database);
        Assert.Equal(
            ["auth.sign_in_failed", "auth.locked_out"],
            rows.TakeLast(2).Select(row => row.Action));
    }

    // B17, B10: five wrong 2FA codes lock access too, and the lockout is recorded.
    [Fact]
    public async Task Lockout_by_wrong_2fa_codes_is_audited()
    {
        await UserCommand.CreateUserAsync(Database);
        string key = await UserCommand.EnableTwoFactorAsync(Database);
        using AuthClient client = StartApi().CreateClient();

        for (int attempt = 1; attempt <= 5; attempt++)
        {
            using HttpResponseMessage failure = await client.LoginAsync(UserCommand.Email, UserCommand.Password, Totp.WrongCode(key, DateTimeOffset.UtcNow));
        }

        IReadOnlyList<AuditRow> rows = await AuditLogRows.ReadAsync(Database);
        string userId = await UserIdAsync();
        AuditRow locked = Assert.Single(rows, row => row.Action == "auth.locked_out");
        Assert.Equal(userId, locked.Actor);
        Assert.Equal(userId, locked.EntityId);
        Assert.Equal(5, rows.Count(row => row.Action == "auth.sign_in_failed" && row.Reason == "wrong_code"));
        Assert.Equal(
            ["auth.sign_in_failed", "auth.locked_out"],
            rows.TakeLast(2).Select(row => row.Action));
    }

    // B17: a sign-out is recorded.
    [Fact]
    public async Task Sign_out_is_audited()
    {
        await UserCommand.CreateUserAsync(Database);
        using AuthClient client = StartApi().CreateClient();
        await client.SignInAsync();

        using HttpResponseMessage logout = await client.LogoutAsync();

        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);
        AuditRow row = Assert.Single(await AuditLogRows.ReadAsync(Database, "auth.sign_out"));
        string userId = await UserIdAsync();
        Assert.Equal(userId, row.Actor);
        Assert.Equal(userId, row.EntityId);
    }

    // B17: the user commands that change something are recorded, with server_command as actor.
    [Fact]
    public async Task User_commands_are_audited()
    {
        await UserCommand.CreateUserAsync(Database);
        string key = await UserCommand.EnableTwoFactorAsync(Database);
        CommandRun reset = await UserCommand.ResetPasswordAsync(Database, "a brand new passphrase");
        Assert.True(reset.ExitCode == 0, reset.Output);

        IReadOnlyList<AuditRow> rows = await AuditLogRows.ReadAsync(Database);
        string userId = await UserIdAsync();
        Assert.Equal(
            ["user.created", "user.password_reset", "user.two_factor_enabled"],
            rows.Select(row => row.Action).Order(StringComparer.Ordinal));
        Assert.All(rows, row =>
        {
            Assert.Equal("server_command", row.Actor);
            Assert.Equal("user", row.Entity);
            Assert.Equal(userId, row.EntityId);
            Assert.Equal("{}", row.Changes);
            Assert.DoesNotContain(UserCommand.Password, row.AllText, StringComparison.Ordinal);
            Assert.DoesNotContain("a brand new passphrase", row.AllText, StringComparison.Ordinal);
            Assert.DoesNotContain(key, row.AllText, StringComparison.OrdinalIgnoreCase);
        });
    }

    // B17 (details): commands that change nothing are not recorded.
    [Fact]
    public async Task User_commands_that_change_nothing_are_not_audited()
    {
        await UserCommand.CreateUserAsync(Database);
        await Database.ResetAuditLogAsync();

        CommandRun refusedCreate = await UserCommand.CreateAsync(Database, "other@example.com", "another long password");
        CommandRun wrongCode = await UserCommand.RunAsync(Database, ["user", "enable-2fa"], output => Totp.WrongCode(UserCommand.KeyFrom(output), DateTimeOffset.UtcNow));
        // Refused by Identity itself (B9), after the command reached the change.
        CommandRun shortPassword = await UserCommand.ResetPasswordAsync(Database, "short");

        Assert.NotEqual(0, refusedCreate.ExitCode);
        Assert.NotEqual(0, wrongCode.ExitCode);
        Assert.NotEqual(0, shortPassword.ExitCode);
        Assert.Empty(await AuditLogRows.ReadAsync(Database));
    }

    private async Task<string> UserIdAsync()
    {
        string? id = await PostgresDatabase.QueryScalarAsync<string>(Database.SuperuserConnectionString, "SELECT id::text FROM app.users");
        Assert.NotNull(id);
        return id;
    }
}
