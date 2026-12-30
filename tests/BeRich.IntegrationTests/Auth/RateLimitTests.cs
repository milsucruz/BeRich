using System.Net;
using System.Text.Json;

using BeRich.IntegrationTests.Database;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;

namespace BeRich.IntegrationTests.Auth;

public sealed class RateLimitTests(MigratedPostgresDatabase database) : AuthTestBase(database)
{
    // B11: sign-in accepts up to 10 attempts per minute per IP; the 11th gets 429 with rate_limit.exceeded.
    [Fact]
    public async Task Eleventh_sign_in_attempt_in_a_minute_from_one_ip_is_refused_and_another_ip_is_not()
    {
        TestServer server = StartApi().Server;
        var first = IPAddress.Parse("203.0.113.10");
        var second = IPAddress.Parse("203.0.113.20");

        for (int attempt = 1; attempt <= 10; attempt++)
        {
            HttpContext accepted = await AttemptAsync(server, first);
            Assert.NotEqual(StatusCodes.Status429TooManyRequests, accepted.Response.StatusCode);
        }

        HttpContext refused = await AttemptAsync(server, first);
        HttpContext other = await AttemptAsync(server, second);

        Assert.Equal(StatusCodes.Status429TooManyRequests, refused.Response.StatusCode);
        using JsonDocument problem = await JsonDocument.ParseAsync(refused.Response.Body, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal("rate_limit.exceeded", problem.RootElement.GetProperty("code").GetString());
        Assert.NotEqual(StatusCodes.Status429TooManyRequests, other.Response.StatusCode);
    }

    /// <summary>A sign-in attempt from a given IP, which the in-memory client cannot choose.</summary>
    private static Task<HttpContext> AttemptAsync(TestServer server, IPAddress ip)
    {
        return server.SendAsync(context =>
        {
            context.Request.Method = HttpMethods.Post;
            context.Request.Scheme = "https";
            context.Request.Path = "/api/v1/auth/login";
            context.Request.ContentType = "application/json";
            context.Request.Body = new MemoryStream("""{"email":"a@example.com","password":"wrong password"}"""u8.ToArray());
            context.Connection.RemoteIpAddress = ip;
        }, TestContext.Current.CancellationToken);
    }
}
