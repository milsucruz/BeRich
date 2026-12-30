using BeRich.Infrastructure.Common.Persistence;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BeRich.IntegrationTests.Database;

[Collection(MigratedDatabaseDefinition.Name)]
public class ApiDatabaseUserTests(MigratedPostgresDatabase database)
{
    // B5: the API connects through ConnectionStrings:App (berich_app), never through the migrator.
    [Fact]
    public async Task Api_connects_as_berich_app_even_when_the_migrator_connection_string_is_available()
    {
        await using WebApplicationFactory<Program> factory = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder =>
            {
                builder.UseSetting("ConnectionStrings:App", database.AppConnectionString);
                builder.UseSetting("ConnectionStrings:Migrator", database.MigratorConnectionString);
            });

        await using AsyncServiceScope scope = factory.Services.CreateAsyncScope();
        AppDbContext context = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        string user = await context.Database
            .SqlQueryRaw<string>("SELECT current_user::text AS \"Value\"")
            .SingleAsync(TestContext.Current.CancellationToken);

        Assert.Equal("berich_app", user);
    }
}
