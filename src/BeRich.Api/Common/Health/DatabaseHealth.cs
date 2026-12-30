using BeRich.Infrastructure.Common.Persistence;

using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace BeRich.Api.Common.Health;

/// <summary><c>GET /health</c>: 200 when the database answers, 503 with <c>service.unavailable</c> when it does not.</summary>
public static class DatabaseHealth
{
    private static readonly TimeSpan _timeout = TimeSpan.FromSeconds(5);

    public static IServiceCollection AddDatabaseHealth(this IServiceCollection services)
    {
        services.AddHealthChecks().AddCheck<DatabaseHealthCheck>("database", timeout: _timeout);
        return services;
    }

    public static IEndpointConventionBuilder MapDatabaseHealth(this IEndpointRouteBuilder endpoints)
    {
        return endpoints
            .MapHealthChecks("/health", new HealthCheckOptions
            {
                ResultStatusCodes =
                {
                    [HealthStatus.Healthy] = StatusCodes.Status200OK,
                    [HealthStatus.Degraded] = StatusCodes.Status503ServiceUnavailable,
                    [HealthStatus.Unhealthy] = StatusCodes.Status503ServiceUnavailable,
                },
                ResponseWriter = WriteAsync,
            })
            .WithMetadata(new HttpMethodMetadata([HttpMethods.Get, HttpMethods.Head]));
    }

    private static async Task WriteAsync(HttpContext context, HealthReport report)
    {
        if (report.Status == HealthStatus.Healthy)
        {
            context.Response.ContentType = "text/plain";
            await context.Response.WriteAsync("Healthy");
            return;
        }

        // Only the code: which check failed, and why, stays out of the response.
        await context.RequestServices.GetRequiredService<IProblemDetailsService>().WriteAsync(new ProblemDetailsContext
        {
            HttpContext = context,
            ProblemDetails = new ProblemDetails { Status = StatusCodes.Status503ServiceUnavailable },
        });
    }

    /// <summary>
    /// Runs a query, because only a round trip proves the database answers: opening a pooled
    /// connection does not. The failure is reported without the exception, so its message is not logged.
    /// </summary>
    private sealed class DatabaseHealthCheck(IServiceProvider services) : IHealthCheck
    {
        public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
        {
            try
            {
                AppDbContext database = services.GetRequiredService<AppDbContext>();
                await database.Database.ExecuteSqlRawAsync("SELECT 1", cancellationToken);
                return HealthCheckResult.Healthy();
            }
#pragma warning disable CA1031 // Any failure means the database is unavailable; the exception is dropped on purpose.
            catch (Exception)
#pragma warning restore CA1031
            {
                return HealthCheckResult.Unhealthy("The database did not answer.");
            }
        }
    }
}
