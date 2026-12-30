using System.Diagnostics;
using System.Text.RegularExpressions;

namespace BeRich.IntegrationTests.Database;

/// <summary>Runs <c>docker compose</c> against the repository's own compose.yaml.</summary>
public static partial class DockerCompose
{
    public static string ComposePath { get; } = Path.Combine(RepositoryRoot(), "compose.yaml");

    /// <summary>The variables compose.yaml refuses to start without (<c>${NAME:?…}</c>).</summary>
    public static string[] RequiredVariables()
    {
        return RequiredVariable().Matches(File.ReadAllText(ComposePath))
            .Select(match => match.Groups["name"].Value)
            .Distinct()
            .ToArray();
    }

    public static async Task<(int ExitCode, string Output, string Error)> RunAsync(
        IReadOnlyDictionary<string, string> environment,
        params string[] arguments)
    {
        var startInfo = new ProcessStartInfo("docker")
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        startInfo.ArgumentList.Add("compose");
        foreach (string argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        foreach ((string name, string value) in environment)
        {
            startInfo.Environment[name] = value;
        }

        using Process process = Process.Start(startInfo)!;
        Task<string> output = process.StandardOutput.ReadToEndAsync(CancellationToken.None);
        Task<string> error = process.StandardError.ReadToEndAsync(CancellationToken.None);
        await process.WaitForExitAsync(CancellationToken.None);

        return (process.ExitCode, await output, await error);
    }

    private static string RepositoryRoot()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "BeRich.slnx")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName
            ?? throw new InvalidOperationException("BeRich.slnx not found above the test output directory.");
    }

    [GeneratedRegex(@"\$\{(?<name>[A-Z_]+):\?")]
    private static partial Regex RequiredVariable();
}
