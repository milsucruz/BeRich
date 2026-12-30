using System.Text;

using BeRich.Infrastructure.Common.Identity;

using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace BeRich.Infrastructure.Common.Persistence;

/// <summary>
/// Puts the Identity tables in the app schema with snake_case names, like the rest of the database
/// (docs/database.md). The names Identity chooses are kept only as the source of the conversion.
/// </summary>
internal static class IdentityConfiguration
{
    private static readonly Dictionary<Type, string> _tables = new()
    {
        [typeof(AppUser)] = "users",
        [typeof(IdentityUserClaim<Guid>)] = "user_claims",
        [typeof(IdentityUserLogin<Guid>)] = "user_logins",
        [typeof(IdentityUserToken<Guid>)] = "user_tokens",
    };

    public static void Apply(ModelBuilder modelBuilder)
    {
        foreach ((Type type, string table) in _tables)
        {
            IMutableEntityType entity = modelBuilder.Model.FindEntityType(type)!;
            entity.SetTableName(table);
            entity.SetSchema(AppDbContext.AppSchema);

            foreach (IMutableProperty property in entity.GetProperties())
            {
                property.SetColumnName(SnakeCase(property.Name));
            }

            entity.FindPrimaryKey()!.SetName($"pk_{table}");

            foreach (IMutableForeignKey foreignKey in entity.GetForeignKeys())
            {
                foreignKey.SetConstraintName($"fk_{table}_{_tables[foreignKey.PrincipalEntityType.ClrType]}");
            }

            foreach (IMutableIndex index in entity.GetIndexes())
            {
                string columns = string.Join('_', index.Properties.Select(property => SnakeCase(property.Name)));
                index.SetDatabaseName($"{(index.IsUnique ? "ux" : "ix")}_{table}_{columns}");
            }
        }
    }

    private static string SnakeCase(string name)
    {
        var builder = new StringBuilder(name.Length + 8);
        for (int i = 0; i < name.Length; i++)
        {
            if (char.IsUpper(name[i]) && i > 0)
            {
                builder.Append('_');
            }

            builder.Append(char.ToLowerInvariant(name[i]));
        }

        return builder.ToString();
    }
}
