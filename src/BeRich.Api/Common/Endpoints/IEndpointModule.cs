namespace BeRich.Api.Common.Endpoints;

/// <summary>
/// Endpoints mapped from the DI container under <c>/api/v1</c>, with its session and CSRF rules.
/// No production code registers one: it lets the tests add endpoints that only exist in the tests,
/// such as the one that exercises idempotency.
/// </summary>
public interface IEndpointModule
{
    void Map(RouteGroupBuilder api);
}
