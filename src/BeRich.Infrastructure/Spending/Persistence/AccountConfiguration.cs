using BeRich.Domain.Spending;
using BeRich.Infrastructure.Common.Persistence;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BeRich.Infrastructure.Spending.Persistence;

internal sealed class AccountConfiguration : IEntityTypeConfiguration<Account>
{
    public void Configure(EntityTypeBuilder<Account> builder)
    {
        builder.ToTable("accounts", AppDbContext.SpendingSchema, table =>
        {
            table.HasCheckConstraint("ck_accounts_type", "type IN ('checking', 'savings', 'cash', 'benefit')");
            table.HasCheckConstraint("ck_accounts_currency", "currency = 'BRL'");
            table.HasCheckConstraint("ck_accounts_emergency_reserve", "NOT (is_emergency_reserve AND type = 'benefit')");
        });

        builder.HasKey(account => account.Id).HasName("pk_accounts");
        builder.Property(account => account.Id).HasColumnName("id")
            .HasConversion(SpendingConverters.AccountId).ValueGeneratedNever();
        builder.Property(account => account.Name).HasColumnName("name");
        builder.Property(account => account.Type).HasColumnName("type").HasConversion(SpendingConverters.AccountType);
        builder.Property(account => account.Currency).HasColumnName("currency");
        builder.Property(account => account.OpenedOn).HasColumnName("opened_on");
        builder.Property(account => account.IsEmergencyReserve).HasColumnName("is_emergency_reserve");
        builder.Property(account => account.IsSystem).HasColumnName("is_system");
        builder.Property(account => account.ArchivedAt).HasColumnName("archived_at");
        builder.Property(account => account.CreatedAt).HasColumnName("created_at");
    }
}
