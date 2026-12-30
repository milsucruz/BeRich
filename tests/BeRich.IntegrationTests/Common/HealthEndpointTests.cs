using System.Net;
using System.Text.Json;

using BeRich.IntegrationTests.Database;

using Microsoft.AspNetCore.Mvc.Testing;

using Npgsql;

namespace BeRich.IntegrationTests.Common;

/// <summary>Owns its own container, because the test stops it.</summary>
public sealed class HealthEndpointTests(PostgresDatabase database) : IClassFixture<PostgresDatabase>
{
    private static readonly string[] _standardFields = ["type", "title", "status", "code", "traceId"];

    // Criterion 14: with the database down, /health answers 503 with service.unavailable and no details.
    [Fact]
    public async Task Health_returns_ok_with_database_and_service_unavailable_without_details_when_it_goes_down()
    {
        // Pooling on, as in a real installation: a stale pooled connection must not hide the failure.
        string appConnectionString = new NpgsqlConnectionStringBuilder(database.AppConnectionString)
        {
            Pooling = true,
        }.ConnectionString;

        await using WebApplicationFactory<Program> factory = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder => builder.UseSetting("ConnectionStrings:App", appConnectionString));
        using HttpClient client = factory.CreateClient();

        using (HttpResponseMessage healthy = await GetHealthAsync(client))
        {
            Assert.Equal(HttpStatusCode.OK, healthy.StatusCode);
        }

        await database.StopAsync();

        using HttpResponseMessage response = await GetHealthAsync(client);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);

        string body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        JsonElement problem = JsonDocument.Parse(body).RootElement;
        Assert.Equal("service.unavailable", problem.GetProperty("code").GetString());
        Assert.Equal(503, problem.GetProperty("status").GetInt32());
        Assert.All(problem.EnumerateObject(), field => Assert.Contains(field.Name, _standardFields));

        string host = new NpgsqlConnectionStringBuilder(appConnectionString).Host!;
        Assert.DoesNotContain("Npgsql", body, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("berich_app", body, StringComparison.Ordinal);
        Assert.DoesNotContain(host, body, StringComparison.Ordinal);

        // B15: the same answer for a client that does not ask for JSON.
        using var plainRequest = new HttpRequestMessage(HttpMethod.Get, "/health");
        plainRequest.Headers.Add("Accept", "text/plain");
        using HttpResponseMessage plain = await client.SendAsync(plainRequest, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, plain.StatusCode);
        Assert.Equal("application/problem+json", plain.Content.Headers.ContentType?.MediaType);
        string plainBody = await plain.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        Assert.Equal("service.unavailable", JsonDocument.Parse(plainBody).RootElement.GetProperty("code").GetString());
    }

    private static Task<HttpResponseMessage> GetHealthAsync(HttpClient client)
    {
        return client.GetAsync(new Uri("/health", UriKind.Relative), TestContext.Current.CancellationToken);
    }
}
