using BeRich.Infrastructure;
using BeRich.Infrastructure.Common.Identity;

using Microsoft.AspNetCore.Identity;

namespace BeRich.Api.Common.Auth;

/// <summary>The Identity rules shared by the API and the user commands.</summary>
public static class UserIdentity
{
    public const int MinimumPasswordLength = 12;

    public static IdentityBuilder AddUserIdentity(this IServiceCollection services)
    {
        return services
            .AddIdentityCore<AppUser>(options =>
            {
                // B9: length is what counts; composition rules push people to predictable passwords.
                options.Password.RequiredLength = MinimumPasswordLength;
                options.Password.RequireDigit = false;
                options.Password.RequireLowercase = false;
                options.Password.RequireUppercase = false;
                options.Password.RequireNonAlphanumeric = false;
                options.Password.RequiredUniqueChars = 1;

                // B10: 5 failures in a row lock access for 15 minutes; wrong 2FA codes count too.
                options.Lockout.AllowedForNewUsers = true;
                options.Lockout.MaxFailedAccessAttempts = 5;
                options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);

                options.User.RequireUniqueEmail = true;
            })
            .AddUserStore()
            .AddDefaultTokenProviders();
    }
}
