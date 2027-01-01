using BeRich.Api.Common.Errors;

using Microsoft.AspNetCore.Antiforgery;

namespace BeRich.Api.Common.Auth;

/// <summary>
/// B14: every request that changes data carries the token of <c>GET /auth/csrf</c> in <c>X-CSRF-TOKEN</c>.
/// Applied to the whole <c>/api/v1</c> group, so a new endpoint cannot forget it.
/// </summary>
public static class CsrfValidation
{
    public const string HeaderName = "X-CSRF-TOKEN";
    public const string CookieName = "berich.csrf";

    /// <summary>Marks the endpoints that check the token, for the OpenAPI document.</summary>
    public sealed class Protected;

    public static IServiceCollection AddCsrfValidation(this IServiceCollection services)
    {
        return services.AddAntiforgery(options =>
        {
            options.HeaderName = HeaderName;
            options.Cookie.Name = CookieName;
            options.Cookie.HttpOnly = true;
            options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
            options.Cookie.SameSite = SameSiteMode.Strict;
        });
    }

    public static bool ChangesData(string method)
    {
        return !(HttpMethods.IsGet(method) || HttpMethods.IsHead(method) || HttpMethods.IsOptions(method));
    }

    public static TBuilder RequireCsrfToken<TBuilder>(this TBuilder builder)
        where TBuilder : IEndpointConventionBuilder
    {
        builder.Add(endpoint => endpoint.Metadata.Add(new Protected()));
        return builder.AddEndpointFilter(async (context, next) =>
        {
            HttpContext http = context.HttpContext;
            if (!ChangesData(http.Request.Method))
            {
                return await next(context);
            }

            IAntiforgery antiforgery = http.RequestServices.GetRequiredService<IAntiforgery>();
            if (!await antiforgery.IsRequestValidAsync(http))
            {
                return ErrorHandling.Problem(StatusCodes.Status400BadRequest, ErrorCodes.CsrfInvalid);
            }

            return await next(context);
        });
    }
}
