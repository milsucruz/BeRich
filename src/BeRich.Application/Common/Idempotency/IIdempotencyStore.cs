namespace BeRich.Application.Common.Idempotency;

/// <summary>
/// B16: runs an operation at most once per <c>Idempotency-Key</c>. The key and the response are saved
/// in the same database transaction as the operation.
/// </summary>
public interface IIdempotencyStore
{
    /// <summary>
    /// Opens the request transaction and waits while another request holds the same key. Returns the
    /// saved response, a reused key, or a started operation that runs inside the transaction.
    /// </summary>
    Task<IdempotencyStart> StartAsync(Guid key, string endpoint, string requestHash, CancellationToken cancellationToken = default);
}

public abstract record IdempotencyStart
{
    private IdempotencyStart()
    {
    }

    /// <summary>The same key and content already succeeded: send its response again.</summary>
    public sealed record Repeated(SavedResponse Response) : IdempotencyStart;

    /// <summary>The key was used with another endpoint or body.</summary>
    public sealed record KeyReused : IdempotencyStart;

    /// <summary>A new key: run the operation, then complete or dispose.</summary>
    public sealed record Started(IIdempotentOperation Operation) : IdempotencyStart;
}

public sealed record SavedResponse(int StatusCode, string Body);

/// <summary>An operation running inside the request transaction.</summary>
public interface IIdempotentOperation : IAsyncDisposable
{
    /// <summary>Saves the key with the response and commits the operation with it.</summary>
    Task CompleteAsync(SavedResponse response, CancellationToken cancellationToken = default);

    // Disposing without completing rolls the operation back, and the key stays free.
}
