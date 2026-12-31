namespace BeRich.Application.Common.Auth;

/// <summary>
/// B10: sign-in attempts run one at a time, so each one reads the failures counted by the previous
/// one. There is a single user, so a single lock covers every attempt.
/// </summary>
public interface ISignInLock
{
    /// <summary>Opens the request transaction and waits until no other attempt is running.</summary>
    Task<ISignInAttempt> AcquireAsync(CancellationToken cancellationToken = default);
}

/// <summary>A sign-in attempt running inside the request transaction.</summary>
public interface ISignInAttempt : IAsyncDisposable
{
    /// <summary>Commits what the attempt wrote and lets the next one run.</summary>
    Task CompleteAsync(CancellationToken cancellationToken = default);

    // Disposing without completing rolls the attempt back.
}
