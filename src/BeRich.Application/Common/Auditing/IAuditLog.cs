namespace BeRich.Application.Common.Auditing;

/// <summary>
/// Writes to <c>app.audit_log</c> (B17). Uses the request's database transaction when there is one,
/// so an audited operation and its record are saved or undone together.
/// </summary>
public interface IAuditLog
{
    Task RecordAsync(AuditRecord record, CancellationToken cancellationToken = default);
}

/// <summary>
/// One audited event. <paramref name="Changes"/> becomes the <c>changes</c> JSON object and must never
/// hold passwords, codes, keys, amounts or typed emails.
/// </summary>
public sealed record AuditRecord(
    string Action,
    string Actor,
    string Entity,
    string EntityId,
    IReadOnlyDictionary<string, string>? Changes = null);
