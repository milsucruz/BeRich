using System.Text;

namespace BeRich.Api.Common.Commands;

/// <summary>
/// What a command reads and writes. On a terminal, secrets are typed without being shown (B9);
/// when the input is redirected, as in scripts and tests, they are read line by line.
/// </summary>
public sealed class CommandConsole(TextReader input, TextWriter output, TextWriter error, bool hideSecrets)
{
    public static CommandConsole System() => new(Console.In, Console.Out, Console.Error, !Console.IsInputRedirected);

    public TextWriter Out { get; } = output;

    public TextWriter Error { get; } = error;

    public string? ReadLine(string prompt)
    {
        Out.Write(prompt);
        return input.ReadLine();
    }

    public string? ReadSecret(string prompt)
    {
        Out.Write(prompt);
        if (!hideSecrets)
        {
            return input.ReadLine();
        }

        var secret = new StringBuilder();
        while (true)
        {
            ConsoleKeyInfo key = Console.ReadKey(intercept: true);
            if (key.Key == ConsoleKey.Enter)
            {
                Out.WriteLine();
                return secret.ToString();
            }

            if (key.Key == ConsoleKey.Backspace)
            {
                if (secret.Length > 0)
                {
                    secret.Length--;
                }
            }
            else if (!char.IsControl(key.KeyChar))
            {
                secret.Append(key.KeyChar);
            }
        }
    }
}
