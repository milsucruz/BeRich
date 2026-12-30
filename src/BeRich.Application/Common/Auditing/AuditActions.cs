namespace BeRich.Application.Common.Auditing;

/// <summary>The values of <c>audit_log.action</c> (spec 01, details of B17).</summary>
public static class AuditActions
{
    public const string SignIn = "auth.sign_in";
    public const string SignInFailed = "auth.sign_in_failed";
    public const string LockedOut = "auth.locked_out";
    public const string SignOut = "auth.sign_out";
    public const string UserCreated = "user.created";
    public const string PasswordReset = "user.password_reset";
    public const string TwoFactorEnabled = "user.two_factor_enabled";
}

/// <summary>Actors that are not the user id.</summary>
public static class AuditActors
{
    /// <summary>A failed sign-in whose email matches no user.</summary>
    public const string Anonymous = "anonymous";

    /// <summary>The <c>user …</c> commands, run on the server.</summary>
    public const string ServerCommand = "server_command";
}

public static class AuditEntities
{
    public const string User = "user";
}
