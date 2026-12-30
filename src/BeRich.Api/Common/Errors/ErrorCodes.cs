namespace BeRich.Api.Common.Errors;

/// <summary>The stable <c>code</c> values of ProblemDetails, as listed in the stage 1 spec.</summary>
public static class ErrorCodes
{
    public const string NotFound = "not_found";
    public const string MethodNotAllowed = "method_not_allowed";
    public const string ServiceUnavailable = "service.unavailable";
    public const string Unexpected = "unexpected";
}
