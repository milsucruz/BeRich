using System.Reflection;

namespace BeRich.IntegrationTests.Database;

/// <summary>Runs the real entry point of the API, as <c>dotnet run --project src/BeRich.Api -- &lt;args&gt;</c> would.</summary>
public static class ApiCommand
{
    public static Task<int> RunAsync(params string[] args)
    {
        // The compiler wraps the async top-level statements in a synchronous Main that blocks on them.
        MethodInfo entryPoint = typeof(Program).Assembly.EntryPoint!;
        return Task.Run(() => (int)entryPoint.Invoke(null, [args])!);
    }
}
