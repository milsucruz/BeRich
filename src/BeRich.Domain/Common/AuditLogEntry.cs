namespace BeRich.Domain.Common;

/// <summary>A record of something the user or the system did. Only ever inserted and read.</summary>
public sealed class AuditLogEntry
{
    public AuditLogEntry(
        DateTimeOffset occurredAt,
        string actor,
        string action,
        string entity,
        string entityId,
        string changes)
    {
        Id = Guid.CreateVersion7(occurredAt);
        OccurredAt = occurredAt;
        Actor = actor;
        Action = action;
        Entity = entity;
        EntityId = entityId;
        Changes = changes;
    }

    public Guid Id { get; private set; }

    public DateTimeOffset OccurredAt { get; private set; }

    public string Actor { get; private set; }

    public string Action { get; private set; }

    public string Entity { get; private set; }

    public string EntityId { get; private set; }

    /// <summary>JSON document with what changed; never passwords, codes or amounts.</summary>
    public string Changes { get; private set; }
}
