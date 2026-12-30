using System.Text;

using BeRich.Api.Common.Commands;
using BeRich.IntegrationTests.Database;

namespace BeRich.IntegrationTests.Auth;

/// <summary>The output of a command and how many answers it asked for.</summary>
public sealed record CommandRun(int ExitCode, string Output, int AnswersRead);

/// <summary>
/// Runs the <c>user</c> commands in process, typing the answers into a redirected input.
/// An answer can depend on what the command printed so far, like the 2FA code computed from the key.
/// </summary>
public static class UserCommand
{
    public const string Email = "owner@example.com";
    public const string Password = "correct horse battery";

    public static async Task<CommandRun> RunAsync(
        MigratedPostgresDatabase database,
        string[] command,
        params Func<string, string>[] answers)
    {
        var output = new StringBuilder();
        using var writer = new StringWriter(output);
        using var input = new ScriptedInput(answers, () => output.ToString());
        var console = new CommandConsole(input, writer, writer, hideSecrets: false);

        string[] args = [.. command, $"--ConnectionStrings:App={database.AppConnectionString}"];
        int exitCode = await CommandLine.RunAsync(args, console, TestContext.Current.CancellationToken);
        return new CommandRun(exitCode, output.ToString(), input.AnswersRead);
    }

    public static Task<CommandRun> CreateAsync(MigratedPostgresDatabase database, string email = Email, string password = Password)
    {
        return RunAsync(database, ["user", "create"], _ => email, _ => password, _ => password);
    }

    /// <summary>Creates the user and asserts it worked.</summary>
    public static async Task CreateUserAsync(MigratedPostgresDatabase database)
    {
        CommandRun run = await CreateAsync(database);
        Assert.True(run.ExitCode == 0, run.Output);
    }

    /// <summary>Runs <c>user enable-2fa</c>, answering with a valid code, and returns the key it showed.</summary>
    public static async Task<string> EnableTwoFactorAsync(MigratedPostgresDatabase database)
    {
        CommandRun run = await RunAsync(database, ["user", "enable-2fa"], output => Totp.Code(KeyFrom(output), DateTimeOffset.UtcNow));
        Assert.True(run.ExitCode == 0, run.Output);
        return KeyFrom(run.Output);
    }

    public static Task<CommandRun> ResetPasswordAsync(MigratedPostgresDatabase database, string newPassword)
    {
        return RunAsync(database, ["user", "reset-password"], _ => newPassword, _ => newPassword);
    }

    /// <summary>The authenticator key, from the line <c>Key: xxxx xxxx …</c> the command prints.</summary>
    public static string KeyFrom(string output)
    {
        string? line = output
            .Split('\n')
            .Select(text => text.Trim())
            .FirstOrDefault(text => text.StartsWith("Key:", StringComparison.Ordinal));
        Assert.NotNull(line);
        return line["Key:".Length..].Replace(" ", string.Empty, StringComparison.Ordinal).ToUpperInvariant();
    }

    private sealed class ScriptedInput(Func<string, string>[] answers, Func<string> outputSoFar) : TextReader
    {
        public int AnswersRead { get; private set; }

        public override string? ReadLine()
        {
            if (AnswersRead >= answers.Length)
            {
                return null;
            }

            return answers[AnswersRead++](outputSoFar());
        }
    }
}
