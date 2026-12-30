using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace BeRich.Infrastructure.Common.Persistence;

/// <summary>Lets <c>dotnet ef migrations add</c> build the model without a database or the API.</summary>
internal sealed class DesignTimeAppDbContextFactory : IDesignTimeDbContextFactory<AppDbContext>
{
    public AppDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<AppDbContext>();
        AppDbContext.ConfigureNpgsql(options, "Host=localhost;Database=berich");
        return new AppDbContext(options.Options);
    }
}
