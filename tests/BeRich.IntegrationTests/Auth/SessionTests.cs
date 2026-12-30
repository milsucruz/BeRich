using System.Net;

using BeRich.IntegrationTests.Database;

namespace BeRich.IntegrationTests.Auth;

public sealed class SessionTests(MigratedPostgresDatabase database) : AuthTestBase(database)
{
    private const string _newPassword = "a brand new passphrase";

    // Criterion 9, B13: after a password reset, an open session stops working within 5 minutes.
    [Fact]
    public async Task Session_stops_working_within_5_minutes_after_a_password_reset()
    {
        await UserCommand.CreateUserAsync(Database);
        AuthApi api = StartApi();
        using AuthClient client = api.CreateClient();
        await client.SignInAsync();
        await AssertSignedIn(client);

        CommandRun reset = await UserCommand.ResetPasswordAsync(Database, _newPassword);
        Assert.True(reset.ExitCode == 0, reset.Output);
        api.Clock.Advance(TimeSpan.FromMinutes(5));

        using HttpResponseMessage me = await client.MeAsync();
        Assert.Equal(HttpStatusCode.Unauthorized, me.StatusCode);
        Assert.Equal("auth.required", await AuthClient.ProblemCodeAsync(me));

        using AuthClient fresh = api.CreateClient();
        using HttpResponseMessage oldPassword = await fresh.LoginAsync(UserCommand.Email, UserCommand.Password);
        Assert.Equal(HttpStatusCode.Unauthorized, oldPassword.StatusCode);
        await fresh.SignInAsync(password: _newPassword);
    }

    // B13: resetting 2FA (enable-2fa run again on a user who has it) ends open sessions within 5 minutes.
    [Fact]
    public async Task Session_stops_working_within_5_minutes_after_a_2fa_reset()
    {
        await UserCommand.CreateUserAsync(Database);
        string key = await UserCommand.EnableTwoFactorAsync(Database);
        AuthApi api = StartApi();
        using AuthClient client = api.CreateClient();
        await client.SignInAsync(code: Totp.Code(key, DateTimeOffset.UtcNow));
        await AssertSignedIn(client);

        await UserCommand.EnableTwoFactorAsync(Database);
        api.Clock.Advance(TimeSpan.FromMinutes(5));

        using HttpResponseMessage me = await client.MeAsync();
        Assert.Equal(HttpStatusCode.Unauthorized, me.StatusCode);
    }

    // B13: the session expires after 8 hours without use, and not before.
    [Fact]
    public async Task Session_expires_after_8_hours_without_use()
    {
        await UserCommand.CreateUserAsync(Database);
        AuthApi api = StartApi();
        using AuthClient client = api.CreateClient();
        await client.SignInAsync();

        api.Clock.Advance(TimeSpan.FromHours(8) - TimeSpan.FromSeconds(1));
        await AssertSignedIn(client);

        api.Clock.Advance(TimeSpan.FromHours(8) + TimeSpan.FromSeconds(1));

        using HttpResponseMessage me = await client.MeAsync();
        Assert.Equal(HttpStatusCode.Unauthorized, me.StatusCode);
    }

    // B13: "without use" means the 8 hours restart at each request, not only after half of them.
    [Fact]
    public async Task Session_used_every_7_hours_stays_open()
    {
        await UserCommand.CreateUserAsync(Database);
        AuthApi api = StartApi();
        using AuthClient client = api.CreateClient();
        await client.SignInAsync();

        api.Clock.Advance(TimeSpan.FromHours(3));
        await AssertSignedIn(client);
        api.Clock.Advance(TimeSpan.FromHours(7));
        await AssertSignedIn(client);
        api.Clock.Advance(TimeSpan.FromHours(7));
        await AssertSignedIn(client);
    }

    private static async Task AssertSignedIn(AuthClient client)
    {
        using HttpResponseMessage me = await client.MeAsync();
        Assert.Equal(HttpStatusCode.OK, me.StatusCode);
    }
}
