using System.Text.Json;

using BeRich.Application.Common.Auditing;
using BeRich.Domain.Common;
using BeRich.Infrastructure.Common.Persistence;

namespace BeRich.Infrastructure.Common.Auditing;

/// <summary>
/// Saves through the request's DbContext, so a record made inside an idempotent operation is
/// committed or undone with it.
/// </summary>
internal sealed class AuditLog(AppDbContext db, TimeProvider clock) : IAuditLog
{
    private static readonly Dictionary<string, string> _noChanges = [];

    public async Task RecordAsync(AuditRecord record, CancellationToken cancellationToken = default)
    {
        string changes = JsonSerializer.Serialize(record.Changes ?? _noChanges);
        db.AuditLog.Add(new AuditLogEntry(clock.GetUtcNow(), record.Actor, record.Action, record.Entity, record.EntityId, changes));
        await db.SaveChangesAsync(cancellationToken);
    }
}
