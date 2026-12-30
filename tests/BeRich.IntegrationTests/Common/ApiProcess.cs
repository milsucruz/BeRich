using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text.RegularExpressions;

namespace BeRich.IntegrationTests.Common;

/// <summary>
/// Runs the built API as a separate process, as in a real installation, and keeps every line it
/// writes to standard output. The port is chosen by the operating system.
/// </summary>
public sealed partial class ApiProcess : IAsyncDisposable
{
    private readonly Process _process;
    private readonly ConcurrentQueue<string> _output = new();
    private readonly TaskCompletionSource<Uri> _address = new(TaskCreationOptions.RunContinuationsAsynchronously);

    private ApiProcess(string environment)
    {
        string apiDirectory = Path.Combine(RepositoryRoot(), "src", "BeRich.Api");
        var startInfo = new ProcessStartInfo("dotnet")
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            WorkingDirectory = apiDirectory,
        };
        startInfo.ArgumentList.Add(typeof(Program).Assembly.Location);
        startInfo.ArgumentList.Add("--urls=http://127.0.0.1:0");
        startInfo.ArgumentList.Add($"--contentRoot={apiDirectory}");
        startInfo.Environment["ASPNETCORE_ENVIRONMENT"] = environment;
        startInfo.Environment["DOTNET_ENVIRONMENT"] = environment;

        _process = new Process { StartInfo = startInfo };
        _process.OutputDataReceived += (_, line) => Receive(line.Data);
        _process.ErrorDataReceived += (_, line) => Receive(line.Data);
    }

    public IReadOnlyCollection<string> Output => _output;

    public static async Task<ApiProcess> StartAsync(string environment, CancellationToken cancellationToken)
    {
        var api = new ApiProcess(environment);
        api._process.Start();
        api._process.BeginOutputReadLine();
        api._process.BeginErrorReadLine();

        Uri address = await api._address.Task.WaitAsync(TimeSpan.FromSeconds(30), cancellationToken);
        api.Client = new HttpClient { BaseAddress = address };
        return api;
    }

    public HttpClient Client { get; private set; } = null!;

    /// <summary>Waits until a line matching the condition is written, since the console logger writes in the background.</summary>
    public async Task<string?> WaitForLineAsync(Func<string, bool> condition, CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(10));
        while (!timeout.IsCancellationRequested)
        {
            string? line = _output.FirstOrDefault(condition);
            if (line is not null)
            {
                return line;
            }

            await Task.Delay(50, CancellationToken.None);
        }

        return null;
    }

    public async ValueTask DisposeAsync()
    {
        Client?.Dispose();
        if (!_process.HasExited)
        {
            _process.Kill(entireProcessTree: true);
            await _process.WaitForExitAsync(CancellationToken.None);
        }

        _process.Dispose();
    }

    private void Receive(string? line)
    {
        if (line is null)
        {
            return;
        }

        _output.Enqueue(line);
        Match match = ListeningAddress().Match(line);
        if (match.Success)
        {
            _address.TrySetResult(new Uri(match.Groups["address"].Value));
        }
    }

    private static string RepositoryRoot()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "BeRich.slnx")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? throw new InvalidOperationException("BeRich.slnx not found above the test output.");
    }

    [GeneratedRegex(@"Now listening on: (?<address>http://127\.0\.0\.1:\d+)")]
    private static partial Regex ListeningAddress();
}
