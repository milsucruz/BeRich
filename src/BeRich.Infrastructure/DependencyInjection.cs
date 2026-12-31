using BeRich.Application.Common.Auditing;
using BeRich.Application.Common.Auth;
using BeRich.Application.Common.Idempotency;
using BeRich.Infrastructure.Common.Auditing;
using BeRich.Infrastructure.Common.Auth;
using BeRich.Infrastructure.Common.Idempotency;
using BeRich.Infrastructure.Common.Persistence;

using Microsoft.AspNetCore.Identity;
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
        services.AddScoped<IAuditLog, AuditLog>();
        services.AddScoped<IIdempotencyStore, IdempotencyStore>();
        services.AddScoped<ISignInLock, SignInLock>();

        return services;
    }

    /// <summary>Keeps the Identity user in the app schema, through the single DbContext.</summary>
    public static IdentityBuilder AddUserStore(this IdentityBuilder builder)
    {
        return builder.AddEntityFrameworkStores<AppDbContext>();
    }
}
