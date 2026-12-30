using BeRich.Infrastructure.Common.Persistence;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace BeRich.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        // The API connects as berich_app. Nothing here touches the database at startup (B6).
        services.AddDbContext<AppDbContext>(options =>
            AppDbContext.ConfigureNpgsql(options, configuration.GetConnectionString("App")
                ?? throw new InvalidOperationException("Connection string 'App' is not configured.")));

        return services;
    }
}
