using System.Net;
using System.Text.Json;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace BeRich.IntegrationTests.Common;

public sealed class ErrorResponseTests : IAsyncDisposable
{
    private const string _throwRoute = "/test/throw";
    private const string _tooLargeRoute = "/test/too-large";
    private const string _exceptionMessage = "internal-detail-6f1c2a";

    private readonly CapturedLogs _logs = new();
    private readonly WebApplicationFactory<Program> _factory;

    public ErrorResponseTests()
    {
        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
            builder.ConfigureServices(services =>
            {
                services.AddSingleton<ILoggerProvider>(_logs);
                services.AddSingleton<IStartupFilter, ThrowingEndpoint>();
            }));
    }

    public async ValueTask DisposeAsync()
    {
        await _factory.DisposeAsync();
    }

    // B15: a route that does not exist answers with ProblemDetails, a code and a traceId.
    [Fact]
    public async Task Unknown_route_returns_problem_details_with_not_found_code()
    {
        using HttpClient client = _factory.CreateClient();

        using HttpResponseMessage response = await client.GetAsync(
            new Uri("/unknown", UriKind.Relative),
            TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        JsonElement problem = await ReadProblemAsync(response);
        Assert.Equal("not_found", problem.GetProperty("code").GetString());
        Assert.Equal(404, problem.GetProperty("status").GetInt32());
        Assert.False(string.IsNullOrWhiteSpace(problem.GetProperty("traceId").GetString()));
    }

    // B15: an existing route called with the wrong method answers with method_not_allowed.
    [Fact]
    public async Task Wrong_method_returns_problem_details_with_method_not_allowed_code()
    {
        using HttpClient client = _factory.CreateClient();

        using HttpResponseMessage response = await client.PostAsync(
            new Uri("/health", UriKind.Relative),
            content: null,
            TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.MethodNotAllowed, response.StatusCode);
        JsonElement problem = await ReadProblemAsync(response);
        Assert.Equal("method_not_allowed", problem.GetProperty("code").GetString());
        Assert.False(string.IsNullOrWhiteSpace(problem.GetProperty("traceId").GetString()));
    }

    // B15: an unexpected failure answers 500 with the unexpected code and exposes no internal
    // details. The logs keep its type but not its message, which could carry data.
    [Fact]
    public async Task Unexpected_exception_returns_unexpected_code_without_internal_details()
    {
        using HttpClient client = _factory.CreateClient();

        using HttpResponseMessage response = await client.GetAsync(
            new Uri(_throwRoute, UriKind.Relative),
            TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        string body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        JsonElement problem = await ReadProblemAsync(response);
        Assert.Equal("unexpected", problem.GetProperty("code").GetString());
        Assert.Equal(500, problem.GetProperty("status").GetInt32());
        Assert.False(string.IsNullOrWhiteSpace(problem.GetProperty("traceId").GetString()));
        Assert.False(problem.TryGetProperty("detail", out _));
        Assert.DoesNotContain(_exceptionMessage, body, StringComparison.Ordinal);
        Assert.DoesNotContain(nameof(InvalidOperationException), body, StringComparison.Ordinal);

        Assert.Contains(_logs.Entries, entry => entry.Contains(nameof(InvalidOperationException), StringComparison.Ordinal));
        Assert.DoesNotContain(_logs.Entries, entry => entry.Contains(_exceptionMessage, StringComparison.Ordinal));
    }

    // B15: "every error" includes clients that do not ask for JSON; the error is still ProblemDetails.
    [Theory]
    [InlineData("/unknown", 404, "not_found")]
    [InlineData(_throwRoute, 500, "unexpected")]
    public async Task Error_is_problem_details_even_when_the_client_does_not_accept_json(string route, int status, string code)
    {
        using HttpClient client = _factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, route);
        request.Headers.Add("Accept", "text/plain");

        using HttpResponseMessage response = await client.SendAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal(status, (int)response.StatusCode);
        string body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        JsonElement problem = await ReadProblemAsync(response);
        Assert.Equal(code, problem.GetProperty("code").GetString());
        Assert.Equal(status, problem.GetProperty("status").GetInt32());
        Assert.False(string.IsNullOrWhiteSpace(problem.GetProperty("traceId").GetString()));
        Assert.DoesNotContain(_exceptionMessage, body, StringComparison.Ordinal);
        Assert.DoesNotContain(_logs.Entries, entry => entry.Contains(_exceptionMessage, StringComparison.Ordinal));
    }

    // B15: a body over the server limit is refused with 413. The in-memory server has no limit, so a
    // route that only exists in the tests answers with that status.
    [Fact]
    public async Task Body_too_large_returns_problem_details_with_validation_failed_code()
    {
        using HttpClient client = _factory.CreateClient();

        using HttpResponseMessage response = await client.GetAsync(
            new Uri(_tooLargeRoute, UriKind.Relative),
            TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, response.StatusCode);
        JsonElement problem = await ReadProblemAsync(response);
        Assert.Equal("validation.failed", problem.GetProperty("code").GetString());
    }

    private static async Task<JsonElement> ReadProblemAsync(HttpResponseMessage response)
    {
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        string body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        return JsonDocument.Parse(body).RootElement.Clone();
    }

    /// <summary>
    /// Adds, at the end of the API pipeline, routes that only exist in the tests: one always throws, the
    /// other answers 413.
    /// It runs inside the error handling configured by Program.
    /// </summary>
    private sealed class ThrowingEndpoint : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            next(app);
            app.Map(_throwRoute, branch => branch.Run(
                _ => throw new InvalidOperationException(_exceptionMessage)));
            app.Map(_tooLargeRoute, branch => branch.Run(context =>
            {
                context.Response.StatusCode = StatusCodes.Status413PayloadTooLarge;
                return Task.CompletedTask;
            }));
        };
    }
}
