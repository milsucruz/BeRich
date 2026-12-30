using System.Text;

using BeRich.Api.Common.Auth;
using BeRich.Application.Common.Auditing;
using BeRich.Infrastructure;
using BeRich.Infrastructure.Common.Identity;

using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace BeRich.Api.Common.Commands;

/// <summary>
/// <c>user create</c>, <c>user reset-password</c> and <c>user enable-2fa</c>: the only way to manage
/// the single user (B8). They connect as berich_app, like the API, and ask for passwords instead of
/// taking them as arguments (B9). Each command that changes the user is audited (B17), right after
/// the change; one that changes nothing is not.
/// </summary>
public static class UserCommands
{
    private const string _issuer = "BeRich";

    public static async Task<int> RunAsync(string[] args, IConfiguration configuration, CommandConsole console, CancellationToken cancellationToken)
    {
        if (args.Any(arg => arg.StartsWith("--password", StringComparison.OrdinalIgnoreCase)))
        {
            await console.Error.WriteLineAsync("A password is never passed as an argument; the command asks for it.");
            return 1;
        }

        if (string.IsNullOrWhiteSpace(configuration.GetConnectionString("App")))
        {
            await console.Error.WriteLineAsync("Connection string 'App' is not configured.");
            return 1;
        }

        await using ServiceProvider services = BuildServices(configuration);
        await using AsyncServiceScope scope = services.CreateAsyncScope();
        UserManager<AppUser> users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
        IAuditLog audit = scope.ServiceProvider.GetRequiredService<IAuditLog>();

        return args switch
        {
            ["user", "create", ..] => await CreateAsync(users, audit, console, cancellationToken),
            ["user", "reset-password", ..] => await ResetPasswordAsync(users, audit, console, cancellationToken),
            ["user", "enable-2fa", ..] => await EnableTwoFactorAsync(
                users,
                audit,
                (IUserAuthenticatorKeyStore<AppUser>)scope.ServiceProvider.GetRequiredService<IUserStore<AppUser>>(),
                console,
                cancellationToken),
            _ => await UnknownAsync(args, console),
        };
    }

    private static async Task<int> CreateAsync(UserManager<AppUser> users, IAuditLog audit, CommandConsole console, CancellationToken cancellationToken)
    {
        if (await users.Users.AnyAsync(cancellationToken))
        {
            await console.Error.WriteLineAsync("A user already exists. Use user reset-password or user enable-2fa.");
            return 1;
        }

        string? email = console.ReadLine("Email: ")?.Trim();
        if (string.IsNullOrEmpty(email))
        {
            await console.Error.WriteLineAsync("The email is required.");
            return 1;
        }

        string? password = await ReadNewPasswordAsync(console);
        if (password is null)
        {
            return 1;
        }

        var user = new AppUser { UserName = email, Email = email };
        IdentityResult result;
        try
        {
            result = await users.CreateAsync(user, password);
        }
        catch (DbUpdateException)
        {
            // Another user was created in the meantime; the database allows only one (B8).
            await console.Error.WriteLineAsync("A user already exists. Use user reset-password or user enable-2fa.");
            return 1;
        }

        await RecordIfSucceededAsync(result, audit, AuditActions.UserCreated, user, cancellationToken);
        return await ReportAsync(result, console, "User created. Run user enable-2fa before using it outside the local environment.");
    }

    private static async Task<int> ResetPasswordAsync(UserManager<AppUser> users, IAuditLog audit, CommandConsole console, CancellationToken cancellationToken)
    {
        AppUser? user = await FindUserAsync(users, console, cancellationToken);
        if (user is null)
        {
            return 1;
        }

        string? password = await ReadNewPasswordAsync(console);
        if (password is null)
        {
            return 1;
        }

        // Changes the hash and the security stamp in one update, which ends the sessions (B13).
        string token = await users.GeneratePasswordResetTokenAsync(user);
        IdentityResult result = await users.ResetPasswordAsync(user, token, password);
        await RecordIfSucceededAsync(result, audit, AuditActions.PasswordReset, user, cancellationToken);
        return await ReportAsync(result, console, "Password changed. Open sessions end within 5 minutes.");
    }

    private static async Task<int> EnableTwoFactorAsync(
        UserManager<AppUser> users,
        IAuditLog audit,
        IUserAuthenticatorKeyStore<AppUser> keys,
        CommandConsole console,
        CancellationToken cancellationToken)
    {
        AppUser? user = await FindUserAsync(users, console, cancellationToken);
        if (user is null)
        {
            return 1;
        }

        // A new key every time: running the command again resets 2FA. The store only stages it in the
        // DbContext; the code is validated against it there, and nothing reaches the database unless
        // the code is right. A wrong code or an interrupted command keeps the previous key working.
        // The store is the same scoped instance the user manager uses, so both see the staged key.
        string key = users.GenerateNewAuthenticatorKey();
        await keys.SetAuthenticatorKeyAsync(user, key, cancellationToken);

        console.Out.WriteLine("Add this key to your authenticator app:");
        console.Out.WriteLine($"Key: {FormatKey(key)}");
        console.Out.WriteLine($"URI: otpauth://totp/{Uri.EscapeDataString(_issuer)}:{Uri.EscapeDataString(user.Email!)}?secret={key}&issuer={Uri.EscapeDataString(_issuer)}&digits=6");

        string code = (console.ReadLine("Code shown by the app: ") ?? string.Empty).Replace(" ", string.Empty, StringComparison.Ordinal);
        if (!await users.VerifyTwoFactorTokenAsync(user, TokenOptions.DefaultAuthenticatorProvider, code))
        {
            await console.Error.WriteLineAsync("Invalid code. Nothing changed; run the command again.");
            return 1;
        }

        // Saves the key, the flag and a new security stamp together; the stamp ends the sessions (B13).
        IdentityResult result = await users.SetTwoFactorEnabledAsync(user, enabled: true);
        await RecordIfSucceededAsync(result, audit, AuditActions.TwoFactorEnabled, user, cancellationToken);
        return await ReportAsync(result, console, "2FA enabled. Open sessions end within 5 minutes.");
    }

    /// <summary>Asks twice, without showing it; null when the two do not match.</summary>
    private static async Task<string?> ReadNewPasswordAsync(CommandConsole console)
    {
        string password = console.ReadSecret($"Password (at least {UserIdentity.MinimumPasswordLength} characters): ") ?? string.Empty;
        string confirmation = console.ReadSecret("Confirm the password: ") ?? string.Empty;
        if (password != confirmation)
        {
            await console.Error.WriteLineAsync("The passwords do not match.");
            return null;
        }

        return password;
    }

    private static async Task<AppUser?> FindUserAsync(UserManager<AppUser> users, CommandConsole console, CancellationToken cancellationToken)
    {
        AppUser? user = await users.Users.SingleOrDefaultAsync(cancellationToken);
        if (user is null)
        {
            await console.Error.WriteLineAsync("There is no user yet. Run user create first.");
        }

        return user;
    }

    /// <summary>
    /// Recorded after the change, not in its transaction: a crash in between would lose the record,
    /// an accepted risk: B17 does not ask for both in one transaction.
    /// </summary>
    private static async Task RecordIfSucceededAsync(IdentityResult result, IAuditLog audit, string action, AppUser user, CancellationToken cancellationToken)
    {
        if (result.Succeeded)
        {
            await audit.RecordAsync(new AuditRecord(action, AuditActors.ServerCommand, AuditEntities.User, user.Id.ToString()), cancellationToken);
        }
    }

    private static async Task<int> ReportAsync(IdentityResult result, CommandConsole console, string success)
    {
        if (result.Succeeded)
        {
            await console.Out.WriteLineAsync(success);
            return 0;
        }

        foreach (IdentityError error in result.Errors)
        {
            await console.Error.WriteLineAsync(error.Description);
        }

        return 1;
    }

    private static async Task<int> UnknownAsync(string[] args, CommandConsole console)
    {
        await console.Error.WriteLineAsync($"Unknown command: {string.Join(' ', args.Take(2))}. Available: user create, user reset-password, user enable-2fa.");
        return 1;
    }

    /// <summary>Groups of four lowercase characters, easier to type into an app.</summary>
    private static string FormatKey(string key)
    {
        var builder = new StringBuilder();
        for (int i = 0; i < key.Length; i += 4)
        {
            builder.Append(key.AsSpan(i, Math.Min(4, key.Length - i))).Append(' ');
        }

        return builder.ToString().TrimEnd().ToLowerInvariant();
    }

    private static ServiceProvider BuildServices(IConfiguration configuration)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDataProtection();
        services.AddSingleton(TimeProvider.System);
        services.AddInfrastructure(configuration);
        services.AddUserIdentity();
        return services.BuildServiceProvider();
    }
}
