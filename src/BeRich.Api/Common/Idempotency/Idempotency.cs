using System.Security.Cryptography;
using System.Text;

using BeRich.Api.Common.Errors;
using BeRich.Application.Common.Idempotency;

namespace BeRich.Api.Common.Idempotency;

/// <summary>
/// B16: endpoints that require <c>Idempotency-Key</c>. The filter is added to the endpoint itself, so
/// it runs after the session and the CSRF filter of the <c>/api/v1</c> group: a repeated request never
/// skips them. Only <c>2xx</c> responses are saved; anything else, or an exception, rolls back.
/// </summary>
public static class Idempotency
{
    public const string HeaderName = "Idempotency-Key";

    public static RouteHandlerBuilder RequireIdempotencyKey(this RouteHandlerBuilder builder)
    {
        return builder
            .WithMetadata(new Required())
            .AddEndpointFilter(InvokeAsync);
    }

    /// <summary>
    /// The filter runs after the body was read for model binding; buffering lets it read the body
    /// again to hash it. Only endpoints that require a key are buffered.
    /// </summary>
    public static IApplicationBuilder UseIdempotencyBuffering(this IApplicationBuilder app)
    {
        return app.Use((context, next) =>
        {
            if (context.GetEndpoint()?.Metadata.GetMetadata<Required>() is not null)
            {
                context.Request.EnableBuffering();
            }

            return next(context);
        });
    }

    private static async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        HttpContext http = context.HttpContext;
        if (!Guid.TryParseExact(http.Request.Headers[HeaderName].ToString(), "D", out Guid key))
        {
            return ErrorHandling.Problem(StatusCodes.Status400BadRequest, ErrorCodes.IdempotencyKeyRequired);
        }

        string endpoint = $"{http.Request.Method} {http.Request.Path}{http.Request.QueryString}";
        string requestHash = await HashAsync(http.Request, endpoint);

        IIdempotencyStore store = http.RequestServices.GetRequiredService<IIdempotencyStore>();
        IdempotencyStart start = await store.StartAsync(key, endpoint, requestHash, http.RequestAborted);
        switch (start)
        {
            case IdempotencyStart.Repeated repeated:
                return new SavedResult(repeated.Response);
            case IdempotencyStart.KeyReused:
                return ErrorHandling.Problem(StatusCodes.Status409Conflict, ErrorCodes.IdempotencyKeyReused);
            case IdempotencyStart.Started started:
                await using (started.Operation)
                {
                    return await RunAsync(context, next, http, started.Operation);
                }

            default:
                throw new InvalidOperationException($"Unknown idempotency start: {start}.");
        }
    }

    /// <summary>
    /// Writes the endpoint's result to a buffer, inside the transaction, to know its status and body
    /// before deciding whether to save them. The buffer is then copied to the real response.
    /// </summary>
    private static async Task<object?> RunAsync(
        EndpointFilterInvocationContext context,
        EndpointFilterDelegate next,
        HttpContext http,
        IIdempotentOperation operation)
    {
        object? result = await next(context);

        Stream responseBody = http.Response.Body;
        using var buffer = new MemoryStream();
        http.Response.Body = buffer;
        try
        {
            await AsResult(result).ExecuteAsync(http);
        }
        finally
        {
            http.Response.Body = responseBody;
        }

        if (http.Response.StatusCode is >= 200 and < 300)
        {
            await operation.CompleteAsync(new SavedResponse(http.Response.StatusCode, Encoding.UTF8.GetString(buffer.ToArray())), http.RequestAborted);
        }

        buffer.Position = 0;
        await buffer.CopyToAsync(responseBody, http.RequestAborted);
        return Results.Empty;
    }

    private static IResult AsResult(object? result)
    {
        return result switch
        {
            IResult value => value,
            null => Results.Empty,
            string text => Results.Text(text),
            _ => Results.Json(result),
        };
    }

    /// <summary>SHA-256 of the method, the path with its query and the body bytes.</summary>
    private static async Task<string> HashAsync(HttpRequest request, string endpoint)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        hash.AppendData(Encoding.UTF8.GetBytes(endpoint + "\n"));

        request.Body.Position = 0;
        byte[] chunk = new byte[16 * 1024];
        int read;
        while ((read = await request.Body.ReadAsync(chunk, request.HttpContext.RequestAborted)) > 0)
        {
            hash.AppendData(chunk, 0, read);
        }

        return Convert.ToHexStringLower(hash.GetHashAndReset());
    }

    /// <summary>Marks the endpoints that require the key.</summary>
    public sealed class Required;

    /// <summary>A saved response, sent again with its status and body; headers are not saved.</summary>
    private sealed class SavedResult(SavedResponse response) : IResult
    {
        public async Task ExecuteAsync(HttpContext httpContext)
        {
            httpContext.Response.StatusCode = response.StatusCode;
            if (response.Body.Length > 0)
            {
                // Only 2xx responses are saved, and the API answers those in JSON.
                httpContext.Response.ContentType = "application/json; charset=utf-8";
                await httpContext.Response.WriteAsync(response.Body, httpContext.RequestAborted);
            }
        }
    }
}
