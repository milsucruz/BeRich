using BeRich.Api.Common.Errors;
using BeRich.Infrastructure.Common.Identity;

using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;

namespace BeRich.Api.Common.Auth;

/// <summary>
/// The four routes of the stage 1 contract. There is no sign-up route (B8): the user is created
/// on the server by <c>user create</c>.
/// </summary>
public static class AuthEndpoints
{
    /// <summary>
    /// Checked when the email does not exist or access is locked, so those answers take as long as a
    /// wrong password and the timing does not reveal whether the user exists or is locked (B10).
    /// </summary>
    private static readonly Lazy<string> _dummyHash = new(() =>
        new PasswordHasher<AppUser>().HashPassword(new AppUser(), Guid.NewGuid().ToString()));

    public static RouteGroupBuilder MapAuthEndpoints(this RouteGroupBuilder api)
    {
        RouteGroupBuilder auth = api.MapGroup("/auth");

        auth.MapGet("/csrf", GetCsrfToken).AllowAnonymous();
        auth.MapPost("/login", LoginAsync).AllowAnonymous().RequireRateLimiting(SignInRateLimit.PolicyName);
        auth.MapPost("/logout", LogoutAsync);
        auth.MapGet("/me", MeAsync);

        return auth;
    }

    public sealed record CsrfTokenResponse(string Token);

    public sealed record LoginRequest(string? Email, string? Password, string? Code);

    public sealed record MeResponse(string Email, bool TwoFactorEnabled);

    private static Ok<CsrfTokenResponse> GetCsrfToken(HttpContext context, IAntiforgery antiforgery)
    {
        AntiforgeryTokenSet tokens = antiforgery.GetAndStoreTokens(context);
        return TypedResults.Ok(new CsrfTokenResponse(tokens.RequestToken!));
    }

    private static async Task<IResult> LoginAsync(
        LoginRequest request,
        UserManager<AppUser> users,
        SignInManager<AppUser> signIn,
        IHostEnvironment environment)
    {
        Dictionary<string, string[]> errors = [];
        if (string.IsNullOrWhiteSpace(request.Email))
        {
            errors["email"] = ["The email is required."];
        }

        if (string.IsNullOrEmpty(request.Password))
        {
            errors["password"] = ["The password is required."];
        }

        if (errors.Count > 0)
        {
            return TypedResults.ValidationProblem(errors, extensions: new Dictionary<string, object?> { ["code"] = ErrorCodes.ValidationFailed });
        }

        AppUser? user = await users.FindByEmailAsync(request.Email!);
        if (user is null)
        {
            users.PasswordHasher.VerifyHashedPassword(new AppUser(), _dummyHash.Value, request.Password!);
            return InvalidCredentials();
        }

        // Counts the failure and refuses while locked, without checking the password (B10).
        SignInResult password = await signIn.CheckPasswordSignInAsync(user, request.Password!, lockoutOnFailure: true);
        if (!password.Succeeded)
        {
            if (password.IsLockedOut)
            {
                // Identity skips the hash while locked; hashing anyway keeps the timing of a wrong password.
                users.PasswordHasher.VerifyHashedPassword(user, _dummyHash.Value, request.Password!);
            }

            return InvalidCredentials();
        }

        if (user.TwoFactorEnabled)
        {
            if (string.IsNullOrWhiteSpace(request.Code))
            {
                return ErrorHandling.Problem(StatusCodes.Status401Unauthorized, ErrorCodes.TwoFactorRequired);
            }

            string code = request.Code.Replace(" ", string.Empty, StringComparison.Ordinal).Replace("-", string.Empty, StringComparison.Ordinal);
            if (!await users.VerifyTwoFactorTokenAsync(user, TokenOptions.DefaultAuthenticatorProvider, code))
            {
                // A wrong code is a failed attempt, like a wrong password.
                await users.AccessFailedAsync(user);
                return InvalidCredentials();
            }

            await users.ResetAccessFailedCountAsync(user);
        }
        else if (!environment.IsDevelopment())
        {
            // B12: outside the local environment, only users with 2FA sign in.
            return ErrorHandling.Problem(StatusCodes.Status403Forbidden, ErrorCodes.TwoFactorSetupRequired);
        }

        await signIn.SignInAsync(user, isPersistent: false);
        return TypedResults.NoContent();
    }

    private static async Task<IResult> LogoutAsync(SignInManager<AppUser> signIn)
    {
        await signIn.SignOutAsync();
        return TypedResults.NoContent();
    }

    private static async Task<IResult> MeAsync(HttpContext context, UserManager<AppUser> users)
    {
        AppUser? user = await users.GetUserAsync(context.User);
        return user is null
            ? ErrorHandling.Problem(StatusCodes.Status401Unauthorized, ErrorCodes.AuthRequired)
            : TypedResults.Ok(new MeResponse(user.Email!, user.TwoFactorEnabled));
    }

    /// <summary>The same answer for an unknown email, a wrong password or code, and locked access (B10).</summary>
    private static IResult InvalidCredentials()
    {
        return ErrorHandling.Problem(StatusCodes.Status401Unauthorized, ErrorCodes.InvalidCredentials);
    }
}
