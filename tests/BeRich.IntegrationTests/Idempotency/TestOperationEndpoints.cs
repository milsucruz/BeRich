using BeRich.Api.Common.Endpoints;
using BeRich.Api.Common.Idempotency;
using BeRich.Application.Common.Auditing;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace BeRich.IntegrationTests.Idempotency;

/// <summary>
/// The endpoint that only exists in the tests (spec 01, criteria 10 to 12). Its operation writes one
/// row to audit_log, in the request transaction, with the note it receives as <c>entity_id</c>; the
/// rows that survive show how many operations were saved.
/// </summary>
public sealed class TestOperationEndpoints : IEndpointModule
{
    public const string Route = "/api/v1/test/operations";
    public const string OtherRoute = "/api/v1/test/other-operations";
    public const string Action = "test.operation";

    public void Map(RouteGroupBuilder api)
    {
        api.MapPost("/test/operations", RunAsync).RequireIdempotencyKey();
        api.MapPost("/test/other-operations", RunAsync).RequireIdempotencyKey();
    }

    /// <summary><c>Outcome</c>: <c>ok</c>, <c>rejected</c> (a 422 after writing) or <c>throws</c> (after writing).</summary>
    public sealed record OperationRequest(string Note, string Outcome = "ok");

    public sealed record OperationResponse(Guid Id, string Note);

    private static async Task<IResult> RunAsync(OperationRequest request, IAuditLog audit, OperationProbe probe, CancellationToken cancellationToken)
    {
        probe.Ran(request.Note);
        await probe.WaitAtGateAsync(cancellationToken);
        await audit.RecordAsync(new AuditRecord(Action, "test", "test", request.Note), cancellationToken);

        return request.Outcome switch
        {
            "rejected" => TypedResults.Problem(statusCode: StatusCodes.Status422UnprocessableEntity),
            "throws" => throw new InvalidOperationException("The test operation failed after writing."),
            // A new id on every run, so a repeated response is told apart from a second run.
            _ => TypedResults.Created($"{Route}/{request.Note}", new OperationResponse(Guid.CreateVersion7(), request.Note)),
        };
    }

    public static void AddTo(IServiceCollection services, OperationProbe probe)
    {
        services.AddSingleton<IEndpointModule, TestOperationEndpoints>();
        services.AddSingleton(probe);
    }
}

/// <summary>
/// Counts how many times the operation ran, outside any transaction, and can hold it at a gate so
/// two requests overlap.
/// </summary>
public sealed class OperationProbe
{
    private readonly Lock _lock = new();
    private readonly Dictionary<string, int> _runs = [];
    private TaskCompletionSource? _gate;

    public int Runs(string note)
    {
        lock (_lock)
        {
            return _runs.GetValueOrDefault(note);
        }
    }

    public void Ran(string note)
    {
        lock (_lock)
        {
            _runs[note] = _runs.GetValueOrDefault(note) + 1;
        }
    }

    public void CloseGate()
    {
        _gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    }

    public void OpenGate()
    {
        _gate?.TrySetResult();
    }

    public Task WaitAtGateAsync(CancellationToken cancellationToken)
    {
        return _gate?.Task.WaitAsync(TimeSpan.FromSeconds(30), cancellationToken) ?? Task.CompletedTask;
    }
}
