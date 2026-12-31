using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;

using BeRich.IntegrationTests.Database;

namespace BeRich.IntegrationTests.Auth;

public sealed class SignInTests(MigratedPostgresDatabase database) : AuthTestBase(database)
{
    // Criterion 2: without a session, /auth/me answers 401 with auth.required.
    [Fact]
    public async Task Me_without_session_returns_auth_required()
    {
        using AuthClient client = StartApi().CreateClient();

        using HttpResponseMessage response = await client.MeAsync();

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("auth.required", await AuthClient.ProblemCodeAsync(response));
    }

    // Criterion 3: a user without 2FA, local environment, signs in with the correct password.
    // The cookie is HttpOnly, Secure and SameSite=Strict (docs/security.md#access).
    [Fact]
    public async Task User_without_2fa_signs_in_locally_and_me_answers()
    {
        await UserCommand.CreateUserAsync(Database);
        using AuthClient client = StartApi().CreateClient();

        using HttpResponseMessage login = await client.LoginAsync(UserCommand.Email, UserCommand.Password);

        Assert.Equal(HttpStatusCode.NoContent, login.StatusCode);
        Assert.True(AuthClient.SetsSessionCookie(login));
        string cookie = login.Headers.GetValues("Set-Cookie").Single(value => value.StartsWith(AuthApi.SessionCookie, StringComparison.Ordinal));
        Assert.Contains("httponly", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("secure", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=strict", cookie, StringComparison.OrdinalIgnoreCase);

        using HttpResponseMessage me = await client.MeAsync();

        Assert.Equal(HttpStatusCode.OK, me.StatusCode);
        JsonElement body = await AuthClient.ReadJsonAsync(me);
        Assert.Equal(UserCommand.Email, body.GetProperty("email").GetString());
        Assert.False(body.GetProperty("twoFactorEnabled").GetBoolean());
    }

    // Criterion 4: a user with 2FA signs in without a code and gets auth.two_factor_required, no cookie.
    [Fact]
    public async Task User_with_2fa_without_code_gets_two_factor_required_and_no_cookie()
    {
        await UserCommand.CreateUserAsync(Database);
        await UserCommand.EnableTwoFactorAsync(Database);
        using AuthClient client = StartApi().CreateClient();

        using HttpResponseMessage login = await client.LoginAsync(UserCommand.Email, UserCommand.Password);

        Assert.Equal(HttpStatusCode.Unauthorized, login.StatusCode);
        Assert.Equal("auth.two_factor_required", await AuthClient.ProblemCodeAsync(login));
        Assert.False(AuthClient.SetsSessionCookie(login));
        using HttpResponseMessage me = await client.MeAsync();
        Assert.Equal(HttpStatusCode.Unauthorized, me.StatusCode);
    }

    // B12: with a valid code the user with 2FA signs in, also outside the local environment.
    [Theory]
    [InlineData("Development")]
    [InlineData("Production")]
    public async Task User_with_2fa_and_a_valid_code_signs_in(string environment)
    {
        await UserCommand.CreateUserAsync(Database);
        string key = await UserCommand.EnableTwoFactorAsync(Database);
        using AuthClient client = StartApi(environment).CreateClient();

        using HttpResponseMessage login = await client.LoginAsync(UserCommand.Email, UserCommand.Password, Totp.Code(key, DateTimeOffset.UtcNow));

        Assert.Equal(HttpStatusCode.NoContent, login.StatusCode);
        Assert.True(AuthClient.SetsSessionCookie(login));
        using HttpResponseMessage me = await client.MeAsync();
        Assert.Equal(HttpStatusCode.OK, me.StatusCode);
        Assert.True((await AuthClient.ReadJsonAsync(me)).GetProperty("twoFactorEnabled").GetBoolean());
    }

    // B10, B12: a wrong code is a wrong credential.
    [Fact]
    public async Task User_with_2fa_and_a_wrong_code_gets_invalid_credentials()
    {
        await UserCommand.CreateUserAsync(Database);
        string key = await UserCommand.EnableTwoFactorAsync(Database);
        using AuthClient client = StartApi().CreateClient();

        using HttpResponseMessage login = await client.LoginAsync(UserCommand.Email, UserCommand.Password, Totp.WrongCode(key, DateTimeOffset.UtcNow));

        Assert.Equal(HttpStatusCode.Unauthorized, login.StatusCode);
        Assert.Equal("auth.invalid_credentials", await AuthClient.ProblemCodeAsync(login));
        Assert.False(AuthClient.SetsSessionCookie(login));
    }

    // Criterion 5, B12: outside the local environment, a user without 2FA gets 403 and no cookie.
    [Fact]
    public async Task User_without_2fa_outside_local_environment_gets_403_and_no_cookie()
    {
        await UserCommand.CreateUserAsync(Database);
        using AuthClient client = StartApi("Production").CreateClient();

        using HttpResponseMessage login = await client.LoginAsync(UserCommand.Email, UserCommand.Password);

        Assert.Equal(HttpStatusCode.Forbidden, login.StatusCode);
        Assert.Equal("auth.two_factor_setup_required", await AuthClient.ProblemCodeAsync(login));
        Assert.False(AuthClient.SetsSessionCookie(login));
        using HttpResponseMessage me = await client.MeAsync();
        Assert.Equal(HttpStatusCode.Unauthorized, me.StatusCode);
    }

    // Contract: logout ends the session.
    [Fact]
    public async Task Logout_ends_the_session()
    {
        await UserCommand.CreateUserAsync(Database);
        using AuthClient client = StartApi().CreateClient();
        await client.SignInAsync();

        using HttpResponseMessage logout = await client.LogoutAsync();

        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);
        using HttpResponseMessage me = await client.MeAsync();
        Assert.Equal(HttpStatusCode.Unauthorized, me.StatusCode);
    }

    // Contract: logout without a session answers 401.
    [Fact]
    public async Task Logout_without_session_returns_auth_required()
    {
        using AuthClient client = StartApi().CreateClient();

        using HttpResponseMessage logout = await client.LogoutAsync();

        Assert.Equal(HttpStatusCode.Unauthorized, logout.StatusCode);
        Assert.Equal("auth.required", await AuthClient.ProblemCodeAsync(logout));
    }

    // validation.failed: missing fields answer 400 with errors per field.
    [Fact]
    public async Task Login_without_email_or_password_returns_validation_failed_per_field()
    {
        using AuthClient client = StartApi().CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/login")
        {
            Content = JsonContent.Create(new { email = "", password = (string?)null }),
        };
        request.Headers.Add(AuthClient.CsrfHeader, await client.GetCsrfTokenAsync());

        using HttpResponseMessage response = await client.Http.SendAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("validation.failed", await AuthClient.ProblemCodeAsync(response));
        JsonElement errors = (await AuthClient.ReadJsonAsync(response)).GetProperty("errors");
        Assert.True(errors.TryGetProperty("email", out _));
        Assert.True(errors.TryGetProperty("password", out _));
    }

    // B15: a body that cannot be read is the client's error, in every environment. There are no
    // errors per field, since no field was read.
    [Theory]
    [InlineData("Development", "{\"email\":", "application/json", 400)]
    [InlineData("Development", "{\"email\":1,\"password\":\"x\"}", "application/json", 400)]
    [InlineData("Development", "", "application/json", 400)]
    [InlineData("Development", "null", "application/json", 400)]
    [InlineData("Development", "{}", "text/plain", 415)]
    [InlineData("Production", "{\"email\":", "application/json", 400)]
    [InlineData("Production", "{}", "text/plain", 415)]
    public async Task Unreadable_body_returns_validation_failed(string environment, string body, string contentType, int status)
    {
        using AuthClient client = StartApi(environment).CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/login")
        {
            Content = new StringContent(body, Encoding.UTF8, contentType),
        };
        request.Headers.Add(AuthClient.CsrfHeader, await client.GetCsrfTokenAsync());

        using HttpResponseMessage response = await client.Http.SendAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal(status, (int)response.StatusCode);
        Assert.Equal("validation.failed", await AuthClient.ProblemCodeAsync(response));
    }
}
