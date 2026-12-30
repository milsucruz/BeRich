using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace BeRich.Api.Common.Errors;

/// <summary>
/// Answers any unhandled exception with 500 and the <c>unexpected</c> code, without details (B15).
/// The log keeps the type and stack trace, not the message, which could carry data.
/// </summary>
public sealed partial class UnexpectedExceptionHandler(
    IProblemDetailsService problemDetails,
    ILogger<UnexpectedExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        LogUnexpected(logger, exception.GetType().FullName, ErrorHandling.TraceId(httpContext), exception.StackTrace);

        httpContext.Response.StatusCode = StatusCodes.Status500InternalServerError;
        return await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = new ProblemDetails { Status = StatusCodes.Status500InternalServerError },
        });
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Unexpected {ExceptionType}, trace {TraceId}. Stack trace: {StackTrace}")]
    private static partial void LogUnexpected(ILogger logger, string? exceptionType, string traceId, string? stackTrace);
}
