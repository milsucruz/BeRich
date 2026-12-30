using BeRich.Domain.Common;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BeRich.Infrastructure.Common.Persistence;

internal sealed class IdempotencyKeyConfiguration : IEntityTypeConfiguration<IdempotencyKey>
{
    public void Configure(EntityTypeBuilder<IdempotencyKey> builder)
    {
        builder.ToTable("idempotency_keys", AppDbContext.AppSchema);

        builder.HasKey(entry => entry.Key).HasName("pk_idempotency_keys");
        builder.Property(entry => entry.Key).HasColumnName("key").ValueGeneratedNever();
        builder.Property(entry => entry.Endpoint).HasColumnName("endpoint");
        builder.Property(entry => entry.RequestHash).HasColumnName("request_hash");
        builder.Property(entry => entry.StatusCode).HasColumnName("status_code");
        builder.Property(entry => entry.Response).HasColumnName("response");
        builder.Property(entry => entry.CreatedAt).HasColumnName("created_at");
    }
}
