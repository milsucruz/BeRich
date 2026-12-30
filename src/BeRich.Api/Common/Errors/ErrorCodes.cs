namespace BeRich.Api.Common.Errors;

/// <summary>The stable <c>code</c> values of ProblemDetails, as listed in the stage 1 spec.</summary>
public static class ErrorCodes
{
    public const string ValidationFailed = "validation.failed";
    public const string CsrfInvalid = "auth.csrf_invalid";
    public const string AuthRequired = "auth.required";
    public const string InvalidCredentials = "auth.invalid_credentials";
    public const string TwoFactorRequired = "auth.two_factor_required";
    public const string TwoFactorSetupRequired = "auth.two_factor_setup_required";
    public const string IdempotencyKeyRequired = "idempotency.key_required";
    public const string IdempotencyKeyReused = "idempotency.key_reused";
    public const string NotFound = "not_found";
    public const string MethodNotAllowed = "method_not_allowed";
    public const string ServiceUnavailable = "service.unavailable";
    public const string RateLimitExceeded = "rate_limit.exceeded";
    public const string Unexpected = "unexpected";
}
