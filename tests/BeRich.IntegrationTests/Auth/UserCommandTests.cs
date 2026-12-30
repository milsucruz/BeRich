using BeRich.IntegrationTests.Database;

namespace BeRich.IntegrationTests.Auth;

public sealed class UserCommandTests(MigratedPostgresDatabase database) : AuthTestBase(database)
{
    // B8: the command is the only way to create the user.
    [Fact]
    public async Task User_create_asks_for_email_and_password_and_creates_the_user()
    {
        CommandRun run = await UserCommand.CreateAsync(Database);

        Assert.True(run.ExitCode == 0, run.Output);
        Assert.Equal(3, run.AnswersRead);
        Assert.Equal(UserCommand.Email, await PostgresDatabase.QueryScalarAsync<string>(
            Database.SuperuserConnectionString, "SELECT email FROM app.users"));
    }

    // Criterion 8, B8: a user already exists, so user create refuses.
    [Fact]
    public async Task User_create_refuses_when_a_user_already_exists()
    {
        await UserCommand.CreateUserAsync(Database);

        CommandRun run = await UserCommand.CreateAsync(Database, "other@example.com", "another long password");

        Assert.NotEqual(0, run.ExitCode);
        Assert.Contains("already exists", run.Output, StringComparison.Ordinal);
        Assert.Equal(1L, await UserCount());
    }

    // B9: the password has at least 12 characters.
    [Fact]
    public async Task User_create_refuses_a_password_shorter_than_12_characters()
    {
        CommandRun shortRun = await UserCommand.CreateAsync(Database, password: "eleven-char");

        Assert.NotEqual(0, shortRun.ExitCode);
        Assert.Equal(0L, await UserCount());

        CommandRun exactRun = await UserCommand.CreateAsync(Database, password: "twelve-chars");

        Assert.True(exactRun.ExitCode == 0, exactRun.Output);
        Assert.Equal(1L, await UserCount());
    }

    // B9: the password is typed, never passed as an argument.
    [Theory]
    [InlineData("create")]
    [InlineData("reset-password")]
    public async Task User_commands_refuse_a_password_passed_as_an_argument(string command)
    {
        CommandRun run = await UserCommand.RunAsync(
            Database,
            ["user", command, "--password", UserCommand.Password],
            _ => UserCommand.Email,
            _ => UserCommand.Password,
            _ => UserCommand.Password);

        Assert.NotEqual(0, run.ExitCode);
        Assert.Equal(0, run.AnswersRead);
        Assert.Contains("never passed as an argument", run.Output, StringComparison.Ordinal);
        Assert.Equal(0L, await UserCount());
    }

    // B9: the password is typed twice; a different confirmation creates nothing.
    [Fact]
    public async Task User_create_refuses_when_the_confirmation_differs()
    {
        CommandRun run = await UserCommand.RunAsync(
            Database,
            ["user", "create"],
            _ => UserCommand.Email,
            _ => UserCommand.Password,
            _ => UserCommand.Password + "x");

        Assert.NotEqual(0, run.ExitCode);
        Assert.Equal(0L, await UserCount());
    }

    // B12: enable-2fa shows a key and only enables 2FA after a valid code.
    [Fact]
    public async Task User_enable_2fa_enables_it_only_after_a_valid_code()
    {
        await UserCommand.CreateUserAsync(Database);

        CommandRun wrong = await UserCommand.RunAsync(
            Database,
            ["user", "enable-2fa"],
            output => Totp.WrongCode(UserCommand.KeyFrom(output), DateTimeOffset.UtcNow));

        Assert.NotEqual(0, wrong.ExitCode);
        Assert.False(await TwoFactorEnabled());

        await UserCommand.EnableTwoFactorAsync(Database);

        Assert.True(await TwoFactorEnabled());
    }

    // enable-2fa validates the code before the new key replaces anything: a wrong code on a second
    // run keeps 2FA on with the previous key, so the user is not locked out of their own app.
    [Fact]
    public async Task User_enable_2fa_again_with_a_wrong_code_keeps_the_previous_key()
    {
        await UserCommand.CreateUserAsync(Database);
        string previousKey = await UserCommand.EnableTwoFactorAsync(Database);

        CommandRun wrong = await UserCommand.RunAsync(
            Database,
            ["user", "enable-2fa"],
            output => Totp.WrongCode(UserCommand.KeyFrom(output), DateTimeOffset.UtcNow));

        Assert.NotEqual(0, wrong.ExitCode);
        Assert.True(await TwoFactorEnabled());
        using AuthClient client = StartApi().CreateClient();
        using HttpResponseMessage login = await client.LoginAsync(UserCommand.Email, UserCommand.Password, Totp.Code(previousKey, DateTimeOffset.UtcNow));
        Assert.Equal(System.Net.HttpStatusCode.NoContent, login.StatusCode);
    }

    // B13, spec commands: running enable-2fa again resets 2FA; only the new key works afterwards.
    [Fact]
    public async Task User_enable_2fa_again_replaces_the_key()
    {
        await UserCommand.CreateUserAsync(Database);
        string previousKey = await UserCommand.EnableTwoFactorAsync(Database);

        string newKey = await UserCommand.EnableTwoFactorAsync(Database);

        Assert.NotEqual(previousKey, newKey);
        using AuthClient client = StartApi().CreateClient();
        using (HttpResponseMessage old = await client.LoginAsync(UserCommand.Email, UserCommand.Password, Totp.Code(previousKey, DateTimeOffset.UtcNow)))
        {
            Assert.Equal(System.Net.HttpStatusCode.Unauthorized, old.StatusCode);
        }

        await client.SignInAsync(code: Totp.Code(newKey, DateTimeOffset.UtcNow));
    }

    // B9: the new password follows the same length rule.
    [Fact]
    public async Task User_reset_password_refuses_a_short_password_and_keeps_the_old_one()
    {
        await UserCommand.CreateUserAsync(Database);
        string? hashBefore = await PasswordHash();

        CommandRun run = await UserCommand.ResetPasswordAsync(Database, "short");

        Assert.NotEqual(0, run.ExitCode);
        Assert.Equal(hashBefore, await PasswordHash());
    }

    /// <summary>Zero when the table does not exist yet: query_to_xml only parses the count when it runs.</summary>
    private Task<long> UserCount()
    {
        return PostgresDatabase.QueryScalarAsync<long>(Database.SuperuserConnectionString, """
            SELECT CASE
                WHEN to_regclass('app.users') IS NULL THEN 0
                ELSE (xpath('/row/c/text()', query_to_xml('SELECT count(*) AS c FROM app.users', false, true, '')))[1]::text::bigint
            END
            """);
    }

    private Task<bool> TwoFactorEnabled()
    {
        return PostgresDatabase.QueryScalarAsync<bool>(Database.SuperuserConnectionString, "SELECT two_factor_enabled FROM app.users");
    }

    private Task<string?> PasswordHash()
    {
        return PostgresDatabase.QueryScalarAsync<string>(Database.SuperuserConnectionString, "SELECT password_hash FROM app.users");
    }
}
