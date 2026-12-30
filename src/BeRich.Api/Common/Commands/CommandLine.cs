using BeRich.Infrastructure.Common.Persistence;

namespace BeRich.Api.Common.Commands;

/// <summary>Server commands, run with <c>dotnet run --project src/BeRich.Api -- &lt;command&gt;</c>.</summary>
public static class CommandLine
{
    public static bool IsCommand(string[] args) => args is ["db", ..];

    public static async Task<int> RunAsync(string[] args, CancellationToken cancellationToken = default)
    {
        // Same configuration sources as the API (appsettings, user-secrets, environment, arguments).
        IConfiguration configuration = WebApplication.CreateBuilder([.. args.Skip(2)]).Configuration;

        return args switch
        {
            ["db", "migrate", ..] => await MigrateAsync(configuration, cancellationToken),
            _ => Unknown(args),
        };
    }

    private static async Task<int> MigrateAsync(IConfiguration configuration, CancellationToken cancellationToken)
    {
        string? connectionString = configuration.GetConnectionString("Migrator");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            await Console.Error.WriteLineAsync("Connection string 'Migrator' is not configured.");
            return 1;
        }

        IReadOnlyList<string> applied = await DatabaseMigrator.MigrateAsync(connectionString, cancellationToken);

        Console.WriteLine(applied.Count == 0
            ? "The database is up to date."
            : $"Applied {applied.Count} migration(s): {string.Join(", ", applied)}.");
        return 0;
    }

    private static int Unknown(string[] args)
    {
        Console.Error.WriteLine($"Unknown command: {string.Join(' ', args.Take(2))}. Available: db migrate.");
        return 1;
    }
}
