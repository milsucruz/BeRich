using System.Diagnostics;

using BeRich.Api.Common.Errors;

namespace BeRich.Api.Common.Logging;

/// <summary>
/// Writes one log line per request with method, route template, status, duration and traceId (B18),
/// plus the error code when the response is ProblemDetails (docs/security.md#logs).
/// Only these fields are logged: never the raw path, query, body, headers or cookies.
/// </summary>
public static partial class RequestLogging
{
    public const string UnmatchedRoute = "unmatched";

    private const string _routeItem = "BeRich.RouteTemplate";

    /// <summary>Outermost middleware, so it sees the final status, including the one set by error handling.</summary>
    public static IApplicationBuilder UseRequestLogging(this IApplicationBuilder app)
    {
        ILogger logger = app.ApplicationServices.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(RequestLogging).FullName!);

        return app.Use(async (context, next) =>
        {
            long started = Stopwatch.GetTimestamp();
            bool failed = true;
            try
            {
                await next(context);
                failed = false;
            }
            finally
            {
                Log(logger, context, failed, started);
            }
        });
    }

    private static void Log(ILogger logger, HttpContext context, bool failed, long started)
    {
        if (!logger.IsEnabled(LogLevel.Information))
        {
            return;
        }

        string route = context.Items[_routeItem] as string ?? UnmatchedRoute;
        int statusCode = failed ? StatusCodes.Status500InternalServerError : context.Response.StatusCode;
        double durationMs = Stopwatch.GetElapsedTime(started).TotalMilliseconds;
        string traceId = ErrorHandling.TraceId(context);
        string? code = ErrorHandling.ErrorCode(context);
        LogRequest(logger, context.Request.Method, route, statusCode, durationMs, traceId, code);
    }

    /// <summary>
    /// Goes right after routing. The exception handler clears the endpoint before writing the error,
    /// so the template is kept in the request items.
    /// </summary>
    public static IApplicationBuilder UseRouteTemplateCapture(this IApplicationBuilder app)
    {
        return app.Use((context, next) =>
        {
            if (context.GetEndpoint() is RouteEndpoint endpoint)
            {
                context.Items[_routeItem] = endpoint.RoutePattern.RawText;
            }

            return next(context);
        });
    }

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "HTTP {Method} {Route} responded {StatusCode} in {DurationMs} ms, trace {TraceId}, code {Code}")]
    private static partial void LogRequest(ILogger logger, string method, string route, int statusCode, double durationMs, string traceId, string? code);
}
