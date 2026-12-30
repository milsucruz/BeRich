using BeRich.Application.Common.Idempotency;
using BeRich.Domain.Common;
using BeRich.Infrastructure.Common.Persistence;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace BeRich.Infrastructure.Common.Idempotency;

/// <summary>
/// The transaction is opened on the request's DbContext, so whatever the endpoint saves through it
/// joins the transaction and is committed with the key, or undone without it.
/// </summary>
internal sealed class IdempotencyStore(AppDbContext db, TimeProvider clock) : IIdempotencyStore
{
    public async Task<IdempotencyStart> StartAsync(Guid key, string endpoint, string requestHash, CancellationToken cancellationToken = default)
    {
        IDbContextTransaction transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            // A lock named after the key, released at commit or rollback: a second request with the
            // same key waits here until the first one ends, then reads what it saved. Two keys with the
            // same 64-bit hash only wait for each other; the lookup below uses the whole key.
            string lockName = key.ToString();
            await db.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock(hashtextextended({lockName}, 0))", cancellationToken);

            IdempotencyKey? saved = await db.IdempotencyKeys
                .AsNoTracking()
                .SingleOrDefaultAsync(entry => entry.Key == key, cancellationToken);
            if (saved is null)
            {
                return new IdempotencyStart.Started(new Operation(db, transaction, clock, key, endpoint, requestHash));
            }

            await transaction.DisposeAsync();
            return saved.Endpoint == endpoint && saved.RequestHash == requestHash
                ? new IdempotencyStart.Repeated(new SavedResponse(saved.StatusCode, saved.Response))
                : new IdempotencyStart.KeyReused();
        }
        catch
        {
            await transaction.DisposeAsync();
            throw;
        }
    }

    private sealed class Operation(
        AppDbContext db,
        IDbContextTransaction transaction,
        TimeProvider clock,
        Guid key,
        string endpoint,
        string requestHash) : IIdempotentOperation
    {
        public async Task CompleteAsync(SavedResponse response, CancellationToken cancellationToken = default)
        {
            db.IdempotencyKeys.Add(new IdempotencyKey(key, endpoint, requestHash, response.StatusCode, response.Body, clock.GetUtcNow()));
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }

        /// <summary>Without a commit, disposing rolls back the operation and leaves the key free.</summary>
        public ValueTask DisposeAsync() => transaction.DisposeAsync();
    }
}
