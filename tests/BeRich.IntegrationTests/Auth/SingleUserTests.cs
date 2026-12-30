using BeRich.IntegrationTests.Database;

using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

using Npgsql;

namespace BeRich.IntegrationTests.Auth;

public sealed class SingleUserTests(MigratedPostgresDatabase database) : AuthTestBase(database)
{
    private const string _uniqueViolation = "23505";

    // B8: only one user can exist, even if something bypasses the command.
    [Fact]
    public async Task Database_refuses_a_second_user()
    {
        await UserCommand.CreateUserAsync(Database);

        PostgresException error = await Assert.ThrowsAsync<PostgresException>(() => PostgresDatabase.ExecuteAsync(
            Database.SuperuserConnectionString,
            $"""
            INSERT INTO app.users (id, user_name, normalized_user_name, email, normalized_email, email_confirmed,
                phone_number_confirmed, two_factor_enabled, lockout_enabled, access_failed_count)
            VALUES ('{Guid.CreateVersion7()}', 'other@example.com', 'OTHER@EXAMPLE.COM', 'other@example.com',
                'OTHER@EXAMPLE.COM', false, false, false, true, 0)
            """));

        Assert.Equal(_uniqueViolation, error.SqlState);
    }

    // B8: there is no sign-up through the API; the auth routes are exactly those of the contract.
    [Fact]
    public void Auth_routes_are_only_those_of_the_contract()
    {
        AuthApi api = StartApi();

        string[] routes = [.. api.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>()
            .Where(endpoint => endpoint.RoutePattern.RawText?.StartsWith("/api/v1/auth", StringComparison.Ordinal) == true)
            .SelectMany(endpoint => (endpoint.Metadata.GetMetadata<HttpMethodMetadata>()?.HttpMethods ?? ["*"])
                .Select(method => $"{method} {endpoint.RoutePattern.RawText}"))
            .Order(StringComparer.Ordinal)];

        Assert.Equal(
            [
                "GET /api/v1/auth/csrf",
                "GET /api/v1/auth/me",
                "POST /api/v1/auth/login",
                "POST /api/v1/auth/logout",
            ],
            routes);
    }
}
