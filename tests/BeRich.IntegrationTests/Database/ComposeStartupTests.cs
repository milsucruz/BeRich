using Npgsql;

namespace BeRich.IntegrationTests.Database;

/// <summary>
/// Starts the real compose.yaml, as <c>docker compose up -d</c> would, under its own project name and
/// volume. Only the published host port is replaced by a random one, so a local database on 5432 does
/// not get in the way; the loopback binding is kept and checked.
/// </summary>
public sealed class ComposeStartupTests : IAsyncLifetime
{
    private const string _migratorPassword = "compose-migrator-password";
    private const string _appPassword = "compose-app-password";

    private readonly string _project = $"berich-test-{Guid.NewGuid():N}"[..24];
    private readonly string _overridePath = Path.Combine(Path.GetTempPath(), $"berich-compose-{Guid.NewGuid():N}.yaml");
    private readonly Dictionary<string, string> _environment = new()
    {
        ["POSTGRES_PASSWORD"] = "compose-superuser-password",
        ["BERICH_MIGRATOR_PASSWORD"] = _migratorPassword,
        ["BERICH_APP_PASSWORD"] = _appPassword,
    };

    public async ValueTask InitializeAsync()
    {
        await File.WriteAllTextAsync(_overridePath, """
            services:
              postgres:
                ports: !override
                  - "127.0.0.1::5432"
            """, TestContext.Current.CancellationToken);
    }

    public async ValueTask DisposeAsync()
    {
        await ComposeAsync("down", "--volumes", "--remove-orphans");
        File.Delete(_overridePath);
    }

    // B4 and B5: docker compose up -d starts PostgreSQL 18 on 127.0.0.1, with both users able to sign in.
    [Fact]
    public async Task Docker_compose_up_starts_the_database_with_both_users_on_loopback_only()
    {
        (int upExit, _, string upError) = await ComposeAsync("up", "--detach", "--wait", "--wait-timeout", "120");
        Assert.True(upExit == 0, upError);

        (int portExit, string published, string portError) = await ComposeAsync("port", "postgres", "5432");
        Assert.True(portExit == 0, portError);
        string[] address = published.Trim().Split(':');
        Assert.Equal("127.0.0.1", address[0]);
        int port = int.Parse(address[1], System.Globalization.CultureInfo.InvariantCulture);

        Assert.Equal("berich_migrator", await CurrentUserAsync(port, "berich_migrator", _migratorPassword));
        Assert.Equal("berich_app", await CurrentUserAsync(port, "berich_app", _appPassword));
        Assert.StartsWith(
            "18.",
            await PostgresDatabase.QueryScalarAsync<string>(
                ConnectionString(port, "berich_app", _appPassword), "SHOW server_version"),
            StringComparison.Ordinal);
    }

    private Task<(int ExitCode, string Output, string Error)> ComposeAsync(params string[] arguments)
    {
        return DockerCompose.RunAsync(
            _environment,
            ["--file", DockerCompose.ComposePath, "--file", _overridePath, "--project-name", _project, .. arguments]);
    }

    private static Task<string?> CurrentUserAsync(int port, string username, string password)
    {
        return PostgresDatabase.QueryScalarAsync<string>(
            ConnectionString(port, username, password), "SELECT current_user::text");
    }

    private static string ConnectionString(int port, string username, string password)
    {
        return new NpgsqlConnectionStringBuilder
        {
            Host = "127.0.0.1",
            Port = port,
            Database = "berich",
            Username = username,
            Password = password,
            Pooling = false,
        }.ConnectionString;
    }
}
