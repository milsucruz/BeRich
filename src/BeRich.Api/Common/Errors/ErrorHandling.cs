using System.Diagnostics;

namespace BeRich.Api.Common.Errors;

/// <summary>
/// Every error leaves the API as ProblemDetails with a stable <c>code</c> and a <c>traceId</c> (B15).
/// The endpoints write the codes they know; an empty error response (401 without a session, 404, 405,
/// 413, 415, 429 or a body that cannot be read) gets the default code of its status from the status code pages.
/// </summary>
public static class ErrorHandling
{
    private static readonly Dictionary<int, string> _codeByStatus = new()
    {
        [StatusCodes.Status400BadRequest] = ErrorCodes.ValidationFailed,
        [StatusCodes.Status401Unauthorized] = ErrorCodes.AuthRequired,
        [StatusCodes.Status404NotFound] = ErrorCodes.NotFound,
        [StatusCodes.Status405MethodNotAllowed] = ErrorCodes.MethodNotAllowed,
        [StatusCodes.Status413PayloadTooLarge] = ErrorCodes.ValidationFailed,
        [StatusCodes.Status415UnsupportedMediaType] = ErrorCodes.ValidationFailed,
        [StatusCodes.Status429TooManyRequests] = ErrorCodes.RateLimitExceeded,
        [StatusCodes.Status500InternalServerError] = ErrorCodes.Unexpected,
        [StatusCodes.Status503ServiceUnavailable] = ErrorCodes.ServiceUnavailable,
    };

    private const string _codeItem = "BeRich.ErrorCode";

    public static IServiceCollection AddErrorHandling(this IServiceCollection services)
    {
        // The framework already adds type, title, status and traceId; only the code is ours.
        services.AddProblemDetails(options => options.CustomizeProblemDetails = context =>
        {
            if (!context.ProblemDetails.Extensions.ContainsKey("code")
                && context.ProblemDetails.Status is int status
                && _codeByStatus.TryGetValue(status, out string? code))
            {
                context.ProblemDetails.Extensions["code"] = code;
            }

            // Kept for the request log, which records the error code (docs/security.md#logs).
            if (context.ProblemDetails.Extensions.TryGetValue("code", out object? written) && written is string value)
            {
                context.HttpContext.Items[_codeItem] = value;
            }
        });
        // Registered after AddProblemDetails, so the framework writer is tried first.
        services.AddSingleton<IProblemDetailsWriter, FallbackProblemDetailsWriter>();
        services.AddExceptionHandler<UnexpectedExceptionHandler>();

        return services;
    }

    public static IApplicationBuilder UseErrorHandling(this IApplicationBuilder app)
    {
        app.UseExceptionHandler();
        app.UseStatusCodePages();
        return app;
    }

    /// <summary>A ProblemDetails result with one of the codes of <see cref="ErrorCodes"/>.</summary>
    public static IResult Problem(int status, string code)
    {
        return TypedResults.Problem(statusCode: status, extensions: new Dictionary<string, object?> { ["code"] = code });
    }

    /// <summary>The <c>code</c> of the ProblemDetails written for this request, if any.</summary>
    public static string? ErrorCode(HttpContext context) => context.Items[_codeItem] as string;

    /// <summary>The same value the framework writes as <c>traceId</c> in ProblemDetails.</summary>
    public static string TraceId(HttpContext context) => Activity.Current?.Id ?? context.TraceIdentifier;
}
