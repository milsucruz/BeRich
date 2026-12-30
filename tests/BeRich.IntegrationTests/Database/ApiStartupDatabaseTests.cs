using System.Net;

using Microsoft.AspNetCore.Mvc.Testing;

namespace BeRich.IntegrationTests.Database;

public class ApiStartupDatabaseTests(PostgresDatabase database) : IClassFixture<PostgresDatabase>
{
    // B6: the API never changes the database on startup.
    [Fact]
    public async Task Api_starts_and_serves_requests_without_creating_anything_in_the_database()
    {
        await using WebApplicationFactory<Program> factory = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder =>
            {
                builder.UseSetting("ConnectionStrings:App", database.AppConnectionString);
                builder.UseSetting("ConnectionStrings:Migrator", database.MigratorConnectionString);
            });

        using HttpClient client = factory.CreateClient();
        using HttpResponseMessage response = await client.GetAsync(
            new Uri("/unknown", UriKind.Relative),
            TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        long userObjects = await PostgresDatabase.QueryScalarAsync<long>(database.SuperuserConnectionString, """
            SELECT count(*)
            FROM pg_class c
            JOIN pg_namespace n ON n.oid = c.relnamespace
            WHERE n.nspname NOT IN ('pg_catalog', 'information_schema', 'pg_toast')
            """);
        Assert.Equal(0, userObjects);
    }
}
