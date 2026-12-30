using BeRich.Domain.Common;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BeRich.Infrastructure.Common.Persistence;

internal sealed class AuditLogEntryConfiguration : IEntityTypeConfiguration<AuditLogEntry>
{
    public void Configure(EntityTypeBuilder<AuditLogEntry> builder)
    {
        builder.ToTable("audit_log", AppDbContext.AppSchema);

        builder.HasKey(entry => entry.Id).HasName("pk_audit_log");
        builder.Property(entry => entry.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(entry => entry.OccurredAt).HasColumnName("occurred_at");
        builder.Property(entry => entry.Actor).HasColumnName("actor");
        builder.Property(entry => entry.Action).HasColumnName("action");
        builder.Property(entry => entry.Entity).HasColumnName("entity");
        builder.Property(entry => entry.EntityId).HasColumnName("entity_id");
        builder.Property(entry => entry.Changes).HasColumnName("changes").HasColumnType("jsonb");
    }
}
