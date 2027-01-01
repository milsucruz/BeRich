using BeRich.Domain.Spending;
using BeRich.Infrastructure.Common.Persistence;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BeRich.Infrastructure.Spending.Persistence;

internal sealed class CategoryConfiguration : IEntityTypeConfiguration<Category>
{
    public void Configure(EntityTypeBuilder<Category> builder)
    {
        builder.ToTable("categories", AppDbContext.SpendingSchema, table =>
            table.HasCheckConstraint("ck_categories_kind", "kind IN ('expense', 'income', 'equity')"));

        builder.HasKey(category => category.Id).HasName("pk_categories");
        builder.Property(category => category.Id).HasColumnName("id")
            .HasConversion(SpendingConverters.CategoryId).ValueGeneratedNever();
        builder.Property(category => category.Name).HasColumnName("name");
        builder.Property(category => category.Kind).HasColumnName("kind").HasConversion(SpendingConverters.CategoryKind);
        builder.Property(category => category.ParentId).HasColumnName("parent_id").HasConversion(SpendingConverters.CategoryId);
        builder.Property(category => category.IsEssential).HasColumnName("is_essential");
        builder.Property(category => category.AcceptsBenefit).HasColumnName("accepts_benefit");
        builder.Property(category => category.IsSystem).HasColumnName("is_system");
        builder.Property(category => category.ArchivedAt).HasColumnName("archived_at");
        builder.Property(category => category.CreatedAt).HasColumnName("created_at");

        builder.HasOne<Category>().WithMany().HasForeignKey(category => category.ParentId)
            .OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_categories_categories");
        builder.HasIndex(category => category.ParentId).HasDatabaseName("ix_categories_parent_id");
    }
}
