using System.ComponentModel.DataAnnotations;

using BeRich.Api.Common.Errors;
using BeRich.Application.Common.Auditing;
using BeRich.Application.Common.Auth;
using BeRich.Infrastructure.Common.Identity;

using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;

namespace BeRich.Api.Common.Auth;

/// <summary>
/// The four routes of the stage 1 contract. There is no sign-up route (B8): the user is created
/// on the server by <c>user create</c>. Every outcome of sign-in and sign-out is audited (B17), with a
/// reason the response never reveals (B10).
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
        auth.MapPost("/login", LoginAsync).AllowAnonymous().RequireRateLimiting(SignInRateLimit.PolicyName)
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status413PayloadTooLarge)
            .ProducesProblem(StatusCodes.Status415UnsupportedMediaType)
            .ProducesProblem(StatusCodes.Status429TooManyRequests);
        auth.MapPost("/logout", LogoutAsync)
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status401Unauthorized);
        auth.MapGet("/me", MeAsync)
            .Produces<MeResponse>()
            .ProducesProblem(StatusCodes.Status401Unauthorized);

        return auth;
    }

    public sealed record CsrfTokenResponse(string Token);

    /// <remarks><c>[Required]</c> only describes the input; the endpoint checks it itself.</remarks>
    public sealed record LoginRequest([property: Required] string? Email, [property: Required] string? Password, string? Code = null);

    public sealed record MeResponse(string Email, bool TwoFactorEnabled);

    /// <summary>The <c>reason</c> of <c>auth.sign_in_failed</c> (spec 01, details of B17).</summary>
    private static class FailureReasons
    {
        public const string UnknownUser = "unknown_user";
        public const string WrongPassword = "wrong_password";
        public const string CodeMissing = "code_missing";
        public const string WrongCode = "wrong_code";
        public const string LockedOut = "locked_out";
        public const string TwoFactorSetupRequired = "two_factor_setup_required";
    }

    private static Ok<CsrfTokenResponse> GetCsrfToken(HttpContext context, IAntiforgery antiforgery)
    {
        AntiforgeryTokenSet tokens = antiforgery.GetAndStoreTokens(context);
        return TypedResults.Ok(new CsrfTokenResponse(tokens.RequestToken!));
    }

    private static async Task<IResult> LoginAsync(
        LoginRequest request,
        UserManager<AppUser> users,
        SignInManager<AppUser> signIn,
        IHostEnvironment environment,
        IAuditLog audit,
        ISignInLock signInLock,
        CancellationToken cancellationToken)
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

        // A client may give up while waiting, but not once its attempt started: hanging up must not
        // undo the failure count or the audit record. Every outcome is committed, refusals included.
        await using ISignInAttempt attempt = await signInLock.AcquireAsync(cancellationToken);
        IResult result = await AttemptSignInAsync(request, users, signIn, environment, audit, CancellationToken.None);
        await attempt.CompleteAsync(CancellationToken.None);
        return result;
    }

    /// <summary>One attempt, with no other running: the user is read after the previous one ended.</summary>
    private static async Task<IResult> AttemptSignInAsync(
        LoginRequest request,
        UserManager<AppUser> users,
        SignInManager<AppUser> signIn,
        IHostEnvironment environment,
        IAuditLog audit,
        CancellationToken cancellationToken)
    {
        AppUser? user = await users.FindByEmailAsync(request.Email!);
        if (user is null)
        {
            users.PasswordHasher.VerifyHashedPassword(new AppUser(), _dummyHash.Value, request.Password!);
            await RecordFailureAsync(audit, null, FailureReasons.UnknownUser, cancellationToken);
            return InvalidCredentials();
        }

        // Read before the attempt: afterwards, IsLockedOut is also true for the failure that locks.
        bool wasLockedOut = await users.IsLockedOutAsync(user);

        // Counts the failure and refuses while locked, without checking the password (B10).
        SignInResult password = await signIn.CheckPasswordSignInAsync(user, request.Password!, lockoutOnFailure: true);
        if (!password.Succeeded)
        {
            if (password.IsLockedOut)
            {
                // Identity skips the hash while locked; hashing anyway keeps the timing of a wrong password.
                users.PasswordHasher.VerifyHashedPassword(user, _dummyHash.Value, request.Password!);
            }

            await RecordFailureAsync(audit, user, wasLockedOut ? FailureReasons.LockedOut : FailureReasons.WrongPassword, cancellationToken);
            if (!wasLockedOut && password.IsLockedOut)
            {
                await RecordAsync(audit, AuditActions.LockedOut, user, cancellationToken);
            }

            return InvalidCredentials();
        }

        if (user.TwoFactorEnabled)
        {
            if (string.IsNullOrWhiteSpace(request.Code))
            {
                // The password was right: worth recording, since someone may know it.
                await RecordFailureAsync(audit, user, FailureReasons.CodeMissing, cancellationToken);
                return ErrorHandling.Problem(StatusCodes.Status401Unauthorized, ErrorCodes.TwoFactorRequired);
            }

            string code = request.Code.Replace(" ", string.Empty, StringComparison.Ordinal).Replace("-", string.Empty, StringComparison.Ordinal);
            if (!await users.VerifyTwoFactorTokenAsync(user, TokenOptions.DefaultAuthenticatorProvider, code))
            {
                // A wrong code is a failed attempt, like a wrong password.
                await users.AccessFailedAsync(user);
                await RecordFailureAsync(audit, user, FailureReasons.WrongCode, cancellationToken);
                if (await users.IsLockedOutAsync(user))
                {
                    await RecordAsync(audit, AuditActions.LockedOut, user, cancellationToken);
                }

                return InvalidCredentials();
            }

            await users.ResetAccessFailedCountAsync(user);
        }
        else if (!environment.IsDevelopment())
        {
            // B12: outside the local environment, only users with 2FA sign in.
            await RecordFailureAsync(audit, user, FailureReasons.TwoFactorSetupRequired, cancellationToken);
            return ErrorHandling.Problem(StatusCodes.Status403Forbidden, ErrorCodes.TwoFactorSetupRequired);
        }

        await signIn.SignInAsync(user, isPersistent: false);
        await RecordAsync(audit, AuditActions.SignIn, user, cancellationToken);
        return TypedResults.NoContent();
    }

    private static async Task<IResult> LogoutAsync(
        HttpContext context,
        SignInManager<AppUser> signIn,
        UserManager<AppUser> users,
        IAuditLog audit,
        CancellationToken cancellationToken)
    {
        // The route requires a session, so the user id is always there.
        string userId = users.GetUserId(context.User)!;
        await signIn.SignOutAsync();
        await audit.RecordAsync(new AuditRecord(AuditActions.SignOut, userId, AuditEntities.User, userId), cancellationToken);
        return TypedResults.NoContent();
    }

    private static async Task<IResult> MeAsync(HttpContext context, UserManager<AppUser> users)
    {
        AppUser? user = await users.GetUserAsync(context.User);
        return user is null
            ? ErrorHandling.Problem(StatusCodes.Status401Unauthorized, ErrorCodes.AuthRequired)
            : TypedResults.Ok(new MeResponse(user.Email!, user.TwoFactorEnabled));
    }

    private static Task RecordAsync(IAuditLog audit, string action, AppUser user, CancellationToken cancellationToken)
    {
        string userId = user.Id.ToString();
        return audit.RecordAsync(new AuditRecord(action, userId, AuditEntities.User, userId), cancellationToken);
    }

    /// <summary>Never records the typed email, password or code; an unknown user is anonymous.</summary>
    private static Task RecordFailureAsync(IAuditLog audit, AppUser? user, string reason, CancellationToken cancellationToken)
    {
        string userId = user?.Id.ToString() ?? string.Empty;
        return audit.RecordAsync(
            new AuditRecord(
                AuditActions.SignInFailed,
                user is null ? AuditActors.Anonymous : userId,
                AuditEntities.User,
                userId,
                new Dictionary<string, string> { ["reason"] = reason }),
            cancellationToken);
    }

    /// <summary>The same answer for an unknown email, a wrong password or code, and locked access (B10).</summary>
    private static IResult InvalidCredentials()
    {
        return ErrorHandling.Problem(StatusCodes.Status401Unauthorized, ErrorCodes.InvalidCredentials);
    }
}
