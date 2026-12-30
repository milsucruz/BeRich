using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using BeRich.IntegrationTests.Database;

using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace BeRich.IntegrationTests.Auth;

/// <summary>
/// The API in memory, connected as berich_app to the test database, with a clock the test controls.
/// Clients use https, so the Secure cookies are sent back.
/// </summary>
public sealed class AuthApi : IAsyncDisposable
{
    public const string SessionCookie = "berich.session";

    private readonly WebApplicationFactory<Program> _factory;

    public AuthApi(MigratedPostgresDatabase database, string environment = "Development", Action<IServiceCollection>? configureServices = null)
    {
        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder => builder
            .UseEnvironment(environment)
            .UseSetting("ConnectionStrings:App", database.AppConnectionString)
            .ConfigureTestServices(services =>
            {
                services.AddSingleton<TimeProvider>(Clock);
                configureServices?.Invoke(services);
            }));
    }

    public FakeClock Clock { get; } = new();

    public TestServer Server => _factory.Server;

    public IServiceProvider Services => _factory.Services;

    public AuthClient CreateClient()
    {
        return new AuthClient(_factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            AllowAutoRedirect = false,
            HandleCookies = true,
        }));
    }

    public async ValueTask DisposeAsync()
    {
        await _factory.DisposeAsync();
    }
}

/// <summary>A browser-like client: it keeps cookies and sends the CSRF token in <c>X-CSRF-TOKEN</c>.</summary>
public sealed class AuthClient(HttpClient http) : IDisposable
{
    public const string CsrfHeader = "X-CSRF-TOKEN";

    public HttpClient Http => http;

    public async Task<string> GetCsrfTokenAsync()
    {
        using HttpResponseMessage response = await http.GetAsync(
            new Uri("/api/v1/auth/csrf", UriKind.Relative),
            TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        JsonElement body = await ReadJsonAsync(response);
        string? token = body.GetProperty("token").GetString();
        Assert.False(string.IsNullOrWhiteSpace(token));
        return token;
    }

    /// <summary>Signs in; with <paramref name="csrfToken"/> null, a fresh token is fetched first.</summary>
    public async Task<HttpResponseMessage> LoginAsync(string email, string password, string? code = null, string? csrfToken = null, bool sendCsrf = true)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/login")
        {
            Content = JsonContent.Create(new { email, password, code }),
        };
        if (sendCsrf)
        {
            request.Headers.Add(CsrfHeader, csrfToken ?? await GetCsrfTokenAsync());
        }

        return await http.SendAsync(request, TestContext.Current.CancellationToken);
    }

    public async Task SignInAsync(string email = UserCommand.Email, string password = UserCommand.Password, string? code = null)
    {
        using HttpResponseMessage response = await LoginAsync(email, password, code);
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    public async Task<HttpResponseMessage> LogoutAsync(bool sendCsrf = true)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/logout");
        if (sendCsrf)
        {
            request.Headers.Add(CsrfHeader, await GetCsrfTokenAsync());
        }

        return await http.SendAsync(request, TestContext.Current.CancellationToken);
    }

    public Task<HttpResponseMessage> MeAsync()
    {
        return http.GetAsync(new Uri("/api/v1/auth/me", UriKind.Relative), TestContext.Current.CancellationToken);
    }

    public void Dispose() => http.Dispose();

    public static async Task<JsonElement> ReadJsonAsync(HttpResponseMessage response)
    {
        string body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        return JsonDocument.Parse(body).RootElement.Clone();
    }

    /// <summary>The <c>code</c> of a ProblemDetails response, after checking it is one.</summary>
    public static async Task<string?> ProblemCodeAsync(HttpResponseMessage response)
    {
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        JsonElement problem = await ReadJsonAsync(response);
        Assert.False(string.IsNullOrWhiteSpace(problem.GetProperty("traceId").GetString()));
        return problem.GetProperty("code").GetString();
    }

    /// <summary>True when the response sets the session cookie.</summary>
    public static bool SetsSessionCookie(HttpResponseMessage response)
    {
        return response.Headers.TryGetValues("Set-Cookie", out IEnumerable<string>? cookies)
            && cookies.Any(cookie => cookie.StartsWith(AuthApi.SessionCookie + "=", StringComparison.Ordinal)
                && !cookie.Contains("expires=Thu, 01 Jan 1970", StringComparison.OrdinalIgnoreCase));
    }
}

[CollectionDefinition(Name)]
public sealed class AuthDatabaseDefinition : ICollectionFixture<MigratedPostgresDatabase>
{
    public const string Name = "Auth database";
}

/// <summary>Every auth test starts without a user, on the database shared by the auth tests.</summary>
[Collection(AuthDatabaseDefinition.Name)]
public abstract class AuthTestBase(MigratedPostgresDatabase database) : IAsyncLifetime
{
    private readonly List<AuthApi> _apis = [];

    protected MigratedPostgresDatabase Database => database;

    protected AuthApi StartApi(string environment = "Development", Action<IServiceCollection>? configureServices = null)
    {
        var api = new AuthApi(database, environment, configureServices);
        _apis.Add(api);
        return api;
    }

    public async ValueTask InitializeAsync()
    {
        await database.ResetUsersAsync();
        await database.ResetAuditLogAsync();
    }

    public async ValueTask DisposeAsync()
    {
        foreach (AuthApi api in _apis)
        {
            await api.DisposeAsync();
        }

        GC.SuppressFinalize(this);
    }
}
