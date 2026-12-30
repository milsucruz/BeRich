using System.Globalization;

using BeRich.Infrastructure.Common.Identity;

using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;

namespace BeRich.Api.Common.Auth;

/// <summary>
/// The session lives in an HttpOnly, Secure, SameSite=Strict cookie (docs/security.md#access).
/// B13: it expires after 8 hours without use, and a new security stamp, written by
/// reset-password and enable-2fa, ends it within 5 minutes.
/// </summary>
public static class Session
{
    public const string CookieName = "berich.session";
    public static readonly TimeSpan IdleTimeout = TimeSpan.FromHours(8);
    public static readonly TimeSpan StampCheckInterval = TimeSpan.FromMinutes(5);

    private const string _stampCheckedAt = "berich.stamp_checked_at";

    public static IServiceCollection AddSessionCookie(this IServiceCollection services)
    {
        services.AddAuthentication(IdentityConstants.ApplicationScheme)
            .AddCookie(IdentityConstants.ApplicationScheme, options =>
            {
                options.Cookie.Name = CookieName;
                options.Cookie.HttpOnly = true;
                options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
                options.Cookie.SameSite = SameSiteMode.Strict;
                options.ExpireTimeSpan = IdleTimeout;
                // Renewal happens in ValidateAsync, on every request, instead of after half the time.
                options.SlidingExpiration = false;
                options.Events = new CookieAuthenticationEvents
                {
                    OnValidatePrincipal = ValidateAsync,
                    // An API answers with a status, not with a redirect to a login page.
                    OnRedirectToLogin = context => SetStatus(context, StatusCodes.Status401Unauthorized),
                    OnRedirectToAccessDenied = context => SetStatus(context, StatusCodes.Status403Forbidden),
                };
            });
        services.AddAuthorization();
        return services;
    }

    /// <summary>
    /// Checks the security stamp at most every 5 minutes and renews the cookie on every request.
    /// The check time is kept in the cookie itself, because renewing moves the issue time that
    /// Identity's own validator relies on, and frequent requests would postpone the check forever.
    /// </summary>
    private static async Task ValidateAsync(CookieValidatePrincipalContext context)
    {
        DateTimeOffset now = context.Options.TimeProvider!.GetUtcNow();
        string? checkedAt = context.Properties.GetString(_stampCheckedAt);
        if (checkedAt is null
            || now - DateTimeOffset.Parse(checkedAt, CultureInfo.InvariantCulture) >= StampCheckInterval)
        {
            SignInManager<AppUser> signIn = context.HttpContext.RequestServices.GetRequiredService<SignInManager<AppUser>>();
            if (await signIn.ValidateSecurityStampAsync(context.Principal) is null)
            {
                context.RejectPrincipal();
                await context.HttpContext.SignOutAsync(IdentityConstants.ApplicationScheme);
                return;
            }

            context.Properties.SetString(_stampCheckedAt, now.ToString("O", CultureInfo.InvariantCulture));
        }

        context.ShouldRenew = true;
    }

    private static Task SetStatus(RedirectContext<CookieAuthenticationOptions> context, int status)
    {
        context.Response.StatusCode = status;
        return Task.CompletedTask;
    }
}
