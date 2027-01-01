using BeRich.Domain.Spending;
using BeRich.Infrastructure.Common.Persistence;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BeRich.Infrastructure.Spending.Persistence;

/// <summary>The zero sum of a transaction is checked by a trigger, created in the migration.</summary>
internal sealed class EntryConfiguration : IEntityTypeConfiguration<Entry>
{
    // A shadow property: in the domain an entry is only reached through its transaction.
    private const string _transactionId = "TransactionId";

    public void Configure(EntityTypeBuilder<Entry> builder)
    {
        builder.ToTable("entries", AppDbContext.SpendingSchema, table =>
        {
            table.HasCheckConstraint("ck_entries_account_or_category", "num_nonnulls(account_id, category_id) = 1");
            table.HasCheckConstraint("ck_entries_amount", "amount <> 0");
        });

        builder.HasKey(entry => entry.Id).HasName("pk_entries");
        builder.Property(entry => entry.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property<TransactionId>(_transactionId).HasColumnName("transaction_id")
            .HasConversion(SpendingConverters.TransactionId);
        builder.Property(entry => entry.AccountId).HasColumnName("account_id").HasConversion(SpendingConverters.AccountId);
        builder.Property(entry => entry.CategoryId).HasColumnName("category_id").HasConversion(SpendingConverters.CategoryId);
        builder.Property(entry => entry.Amount).HasColumnName("amount")
            .HasConversion(SpendingConverters.Money).HasPrecision(19, 2);

        builder.HasOne<Account>().WithMany().HasForeignKey(entry => entry.AccountId)
            .OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_entries_accounts");
        builder.HasOne<Category>().WithMany().HasForeignKey(entry => entry.CategoryId)
            .OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_entries_categories");

        builder.HasIndex(_transactionId).HasDatabaseName("ix_entries_transaction_id");
        builder.HasIndex(nameof(Entry.AccountId), _transactionId).HasDatabaseName("ix_entries_account_id_transaction_id");
        builder.HasIndex(nameof(Entry.CategoryId), _transactionId).HasDatabaseName("ix_entries_category_id_transaction_id");
    }
}
