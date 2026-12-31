using BeRich.Application.Common.Auth;
using BeRich.Infrastructure.Common.Persistence;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace BeRich.Infrastructure.Common.Auth;

/// <summary>
/// A database lock held by a transaction on the request's DbContext, so the failure count and the
/// audit records of one attempt are committed before the next one reads the user.
/// </summary>
internal sealed class SignInLock(AppDbContext db) : ISignInLock
{
    public async Task<ISignInAttempt> AcquireAsync(CancellationToken cancellationToken = default)
    {
        IDbContextTransaction transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            // Released at commit or rollback.
            await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(hashtextextended('sign-in', 0))", cancellationToken);
            return new Attempt(transaction);
        }
        catch
        {
            await transaction.DisposeAsync();
            throw;
        }
    }

    private sealed class Attempt(IDbContextTransaction transaction) : ISignInAttempt
    {
        public Task CompleteAsync(CancellationToken cancellationToken = default) => transaction.CommitAsync(cancellationToken);

        public ValueTask DisposeAsync() => transaction.DisposeAsync();
    }
}
