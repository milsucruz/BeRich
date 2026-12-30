using System.Net;

using BeRich.IntegrationTests.Database;

namespace BeRich.IntegrationTests.Auth;

public sealed class CsrfTests(MigratedPostgresDatabase database) : AuthTestBase(database)
{
    // Criterion 7, B14: signing in without a CSRF token gets auth.csrf_invalid, and no session.
    [Fact]
    public async Task Login_without_csrf_token_returns_csrf_invalid()
    {
        await UserCommand.CreateUserAsync(Database);
        using AuthClient client = StartApi().CreateClient();

        using HttpResponseMessage login = await client.LoginAsync(UserCommand.Email, UserCommand.Password, sendCsrf: false);

        Assert.Equal(HttpStatusCode.BadRequest, login.StatusCode);
        Assert.Equal("auth.csrf_invalid", await AuthClient.ProblemCodeAsync(login));
        Assert.False(AuthClient.SetsSessionCookie(login));
    }

    // B14: a made-up token is refused like a missing one.
    [Fact]
    public async Task Login_with_an_invalid_csrf_token_returns_csrf_invalid()
    {
        await UserCommand.CreateUserAsync(Database);
        using AuthClient client = StartApi().CreateClient();
        await client.GetCsrfTokenAsync();

        using HttpResponseMessage login = await client.LoginAsync(UserCommand.Email, UserCommand.Password, csrfToken: "not-a-token");

        Assert.Equal(HttpStatusCode.BadRequest, login.StatusCode);
        Assert.Equal("auth.csrf_invalid", await AuthClient.ProblemCodeAsync(login));
        Assert.False(AuthClient.SetsSessionCookie(login));
    }

    // Criterion 7, B14: signing out without a CSRF token gets auth.csrf_invalid, and the session stays.
    [Fact]
    public async Task Logout_without_csrf_token_returns_csrf_invalid()
    {
        await UserCommand.CreateUserAsync(Database);
        using AuthClient client = StartApi().CreateClient();
        await client.SignInAsync();

        using HttpResponseMessage logout = await client.LogoutAsync(sendCsrf: false);

        Assert.Equal(HttpStatusCode.BadRequest, logout.StatusCode);
        Assert.Equal("auth.csrf_invalid", await AuthClient.ProblemCodeAsync(logout));
        using HttpResponseMessage me = await client.MeAsync();
        Assert.Equal(HttpStatusCode.OK, me.StatusCode);
    }

    // Contract: the token must be requested again after sign-in; the old one no longer works.
    [Fact]
    public async Task Token_from_before_sign_in_is_refused_after_it()
    {
        await UserCommand.CreateUserAsync(Database);
        using AuthClient client = StartApi().CreateClient();
        string anonymousToken = await client.GetCsrfTokenAsync();
        using (HttpResponseMessage login = await client.LoginAsync(UserCommand.Email, UserCommand.Password, csrfToken: anonymousToken))
        {
            Assert.Equal(HttpStatusCode.NoContent, login.StatusCode);
        }

        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/logout");
        request.Headers.Add(AuthClient.CsrfHeader, anonymousToken);
        using HttpResponseMessage logout = await client.Http.SendAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, logout.StatusCode);
        Assert.Equal("auth.csrf_invalid", await AuthClient.ProblemCodeAsync(logout));
    }
}
