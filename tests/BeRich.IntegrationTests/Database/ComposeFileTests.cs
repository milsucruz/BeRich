using System.Text.Json;

namespace BeRich.IntegrationTests.Database;

public class ComposeFileTests
{
    // B4: PostgreSQL 18.
    [Fact]
    public void Compose_runs_postgresql_18()
    {
        Assert.Equal("postgres:18", PostgresDatabase.ComposeImage());
    }

    // B4: reachable only on 127.0.0.1. Docker Compose normalizes the short and long port syntaxes,
    // so every published port of every service is checked, whatever way it is written.
    [Fact]
    public async Task Compose_publishes_ports_only_on_the_loopback_interface()
    {
        Dictionary<string, string> placeholders = DockerCompose.RequiredVariables()
            .ToDictionary(name => name, _ => "placeholder");

        (int exitCode, string output, string error) = await DockerCompose.RunAsync(
            placeholders, "--file", DockerCompose.ComposePath, "config", "--format", "json");

        Assert.True(exitCode == 0, error);
        using JsonDocument config = JsonDocument.Parse(output);
        string?[] hostIps = config.RootElement.GetProperty("services").EnumerateObject()
            .Where(service => service.Value.TryGetProperty("ports", out _))
            .SelectMany(service => service.Value.GetProperty("ports").EnumerateArray())
            .Select(port => port.TryGetProperty("host_ip", out JsonElement ip) ? ip.GetString() : null)
            .ToArray();

        Assert.NotEmpty(hostIps);
        Assert.All(hostIps, ip => Assert.Equal("127.0.0.1", ip));
    }

    // B4: every password the compose file needs has a placeholder in .env.example.
    [Fact]
    public void Env_example_declares_every_variable_the_compose_file_requires()
    {
        string example = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, ".env.example"));
        string[] required = DockerCompose.RequiredVariables();

        Assert.NotEmpty(required);
        Assert.All(required, name => Assert.Matches($"(?m)^{name}=.+$", example));
    }
}
