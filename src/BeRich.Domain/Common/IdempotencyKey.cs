namespace BeRich.Domain.Common;

/// <summary>
/// B16: an <c>Idempotency-Key</c> already used, with the request it came with and the response it got.
/// Saved in the same transaction as the operation, and only when it succeeded.
/// </summary>
public sealed class IdempotencyKey
{
    public IdempotencyKey(Guid key, string endpoint, string requestHash, int statusCode, string response, DateTimeOffset createdAt)
    {
        Key = key;
        Endpoint = endpoint;
        RequestHash = requestHash;
        StatusCode = statusCode;
        Response = response;
        CreatedAt = createdAt;
    }

    public Guid Key { get; private set; }

    /// <summary>The method and the path with its query, such as <c>POST /api/v1/transactions</c>.</summary>
    public string Endpoint { get; private set; }

    /// <summary>Hex SHA-256 of the method, the path with its query and the body bytes.</summary>
    public string RequestHash { get; private set; }

    public int StatusCode { get; private set; }

    /// <summary>The response body, sent again as it was.</summary>
    public string Response { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }
}
