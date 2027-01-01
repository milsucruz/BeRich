using BeRich.Domain.Spending;
using BeRich.Infrastructure.Common.Persistence;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BeRich.Infrastructure.Spending.Persistence;

internal sealed class TransactionConfiguration : IEntityTypeConfiguration<Transaction>
{
    public void Configure(EntityTypeBuilder<Transaction> builder)
    {
        builder.ToTable("transactions", AppDbContext.SpendingSchema, table =>
        {
            table.HasCheckConstraint("ck_transactions_kind", "kind IN ('expense', 'income', 'refund', 'transfer', 'opening')");
            table.HasCheckConstraint("ck_transactions_source", "source IN ('manual', 'import', 'recurrence', 'investments', 'lending')");
        });

        builder.HasKey(transaction => transaction.Id).HasName("pk_transactions");
        builder.Property(transaction => transaction.Id).HasColumnName("id")
            .HasConversion(SpendingConverters.TransactionId).ValueGeneratedNever();
        builder.Property(transaction => transaction.OccurredOn).HasColumnName("occurred_on");
        builder.Property(transaction => transaction.Description).HasColumnName("description");
        builder.Property(transaction => transaction.Notes).HasColumnName("notes");
        builder.Property(transaction => transaction.Kind).HasColumnName("kind").HasConversion(SpendingConverters.TransactionKind);
        builder.Property(transaction => transaction.Source).HasColumnName("source").HasConversion(SpendingConverters.TransactionSource);
        builder.Property(transaction => transaction.CreatedAt).HasColumnName("created_at");

        builder.HasIndex(transaction => new { transaction.OccurredOn, transaction.Id })
            .IsDescending(true, false).HasDatabaseName("ix_transactions_occurred_on_id");

        builder.HasMany(transaction => transaction.Entries).WithOne().HasForeignKey("TransactionId")
            .IsRequired().OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_entries_transactions");
    }
}
