using System.Net;
using System.Text;
using System.Text.Json;

namespace BeRich.IntegrationTests.Common;

public sealed class RequestLoggingTests
{
    private const string _email = "person@example.com";
    private const string _cookieValue = "cookie-value-9b3e71";
    private const string _bodyMarker = "body-marker-4d82f0";

    // B18: the real API, outside the local environment, writes JSON logs with route, duration, status
    // and traceId for each request, plus the error code (docs/security.md#logs), without request body,
    // cookies or email.
    [Fact]
    public async Task Request_is_logged_as_json_with_route_duration_status_and_trace_id_without_private_data()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiProcess api = await ApiProcess.StartAsync("Production", cancellationToken);

        using var request = new HttpRequestMessage(HttpMethod.Post, $"/unknown?email={_email}")
        {
            Content = new StringContent($$"""{ "email": "{{_email}}", "note": "{{_bodyMarker}}" }""", Encoding.UTF8, "application/json"),
        };
        request.Headers.Add("Cookie", $"session={_cookieValue}");
        using HttpResponseMessage response = await api.Client.SendAsync(request, cancellationToken);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        string problem = await response.Content.ReadAsStringAsync(cancellationToken);
        string traceId = JsonDocument.Parse(problem).RootElement.GetProperty("traceId").GetString()!;

        string? requestLine = await api.WaitForLineAsync(line => line.Contains(traceId, StringComparison.Ordinal), cancellationToken);
        Assert.NotNull(requestLine);

        Assert.All(api.Output, line => Assert.True(IsJsonObject(line), $"Not a JSON log line: {line}"));

        JsonElement state = JsonDocument.Parse(requestLine).RootElement.GetProperty("State");
        Assert.Equal("POST", state.GetProperty("Method").GetString());
        Assert.Equal("unmatched", state.GetProperty("Route").GetString());
        Assert.Equal(404, state.GetProperty("StatusCode").GetInt32());
        Assert.True(state.GetProperty("DurationMs").GetDouble() >= 0);
        Assert.Equal(traceId, state.GetProperty("TraceId").GetString());
        Assert.Equal("not_found", state.GetProperty("Code").GetString());

        Assert.All(api.Output, line =>
        {
            Assert.DoesNotContain(_email, line, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain(_cookieValue, line, StringComparison.Ordinal);
            Assert.DoesNotContain(_bodyMarker, line, StringComparison.Ordinal);
        });
    }

    // B18: a matched request is logged with its route template, never the raw path, and with the
    // error code (docs/security.md#logs).
    [Fact]
    public async Task Matched_request_is_logged_with_its_route_template()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiProcess api = await ApiProcess.StartAsync("Production", cancellationToken);

        using HttpResponseMessage response = await api.Client.GetAsync(new Uri("/health", UriKind.Relative), cancellationToken);

        string? requestLine = await api.WaitForLineAsync(
            line => IsJsonObject(line) && JsonDocument.Parse(line).RootElement.TryGetProperty("State", out JsonElement state)
                && state.TryGetProperty("Route", out _),
            cancellationToken);
        Assert.NotNull(requestLine);

        JsonElement logged = JsonDocument.Parse(requestLine).RootElement.GetProperty("State");
        Assert.Equal("/health", logged.GetProperty("Route").GetString());
        Assert.Equal((int)response.StatusCode, logged.GetProperty("StatusCode").GetInt32());

        // Without a configured database /health fails, so the error code is logged with it.
        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal("service.unavailable", logged.GetProperty("Code").GetString());
    }

    private static bool IsJsonObject(string line)
    {
        try
        {
            using JsonDocument document = JsonDocument.Parse(line);
            return document.RootElement.ValueKind == JsonValueKind.Object;
        }
        catch (JsonException)
        {
            return false;
        }
    }
}
