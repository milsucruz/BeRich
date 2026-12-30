using System.Net;
using System.Net.Http.Json;

using BeRich.IntegrationTests.Auth;
using BeRich.IntegrationTests.Common;
using BeRich.IntegrationTests.Database;

namespace BeRich.IntegrationTests.Idempotency;

public sealed class IdempotencyTests(MigratedPostgresDatabase database) : AuthTestBase(database)
{
    private readonly OperationProbe _probe = new();

    // Criterion 10, B16: the same key and content get the same response, and the operation does not run again.
    [Fact]
    public async Task Repeating_a_finished_operation_returns_the_same_response_without_running_again()
    {
        using AuthClient client = await SignedInClientAsync();
        string key = NewKey();
        string note = NewNote();

        using HttpResponseMessage first = await PostAsync(client, key, note);
        string firstBody = await BodyAsync(first);
        using HttpResponseMessage second = await PostAsync(client, key, note);

        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.Equal(first.StatusCode, second.StatusCode);
        Assert.Equal(firstBody, await BodyAsync(second));
        Assert.Equal(1, _probe.Runs(note));
        Assert.Single(await OperationRowsAsync(note));
    }

    // Criterion 11, B16: reusing the key with other content gets 409 with idempotency.key_reused.
    [Fact]
    public async Task Reusing_a_key_with_other_content_returns_409()
    {
        using AuthClient client = await SignedInClientAsync();
        string key = NewKey();
        string note = NewNote();
        using HttpResponseMessage first = await PostAsync(client, key, note);
        Assert.Equal(HttpStatusCode.Created, first.StatusCode);

        string otherNote = NewNote();
        using HttpResponseMessage reused = await PostAsync(client, key, otherNote);

        Assert.Equal(HttpStatusCode.Conflict, reused.StatusCode);
        Assert.Equal("idempotency.key_reused", await AuthClient.ProblemCodeAsync(reused));
        Assert.Equal(0, _probe.Runs(otherNote));
    }

    // B16 (details): the same key and body on another endpoint is other content too.
    [Fact]
    public async Task Reusing_a_key_on_another_endpoint_returns_409()
    {
        using AuthClient client = await SignedInClientAsync();
        string key = NewKey();
        string note = NewNote();
        using HttpResponseMessage first = await PostAsync(client, key, note);
        Assert.Equal(HttpStatusCode.Created, first.StatusCode);

        using HttpResponseMessage reused = await PostAsync(client, key, note, route: TestOperationEndpoints.OtherRoute);

        Assert.Equal(HttpStatusCode.Conflict, reused.StatusCode);
        Assert.Equal("idempotency.key_reused", await AuthClient.ProblemCodeAsync(reused));
        Assert.Equal(1, _probe.Runs(note));
    }

    // B16 (details): the query is part of the content, so the same key on another query gets 409.
    [Fact]
    public async Task Reusing_a_key_with_another_query_returns_409()
    {
        using AuthClient client = await SignedInClientAsync();
        string key = NewKey();
        string note = NewNote();
        using HttpResponseMessage first = await PostAsync(client, key, note, route: TestOperationEndpoints.Route + "?page=1");
        Assert.Equal(HttpStatusCode.Created, first.StatusCode);

        using HttpResponseMessage reused = await PostAsync(client, key, note, route: TestOperationEndpoints.Route + "?page=2");

        Assert.Equal(HttpStatusCode.Conflict, reused.StatusCode);
        Assert.Equal("idempotency.key_reused", await AuthClient.ProblemCodeAsync(reused));
        Assert.Equal(1, _probe.Runs(note));
    }

    // Criterion 12, B16: two simultaneous requests with the same key; the operation happens once.
    // The first one is held inside the operation until the second one is waiting or has run too.
    [Fact]
    public async Task Two_simultaneous_requests_with_the_same_key_run_the_operation_once()
    {
        using AuthClient client = await SignedInClientAsync();
        string key = NewKey();
        string note = NewNote();
        _probe.CloseGate();

        Task<HttpResponseMessage> first = PostAsync(client, key, note);
        await WaitUntilAsync(() => Task.FromResult(_probe.Runs(note) == 1), "the first request to reach the operation");
        Task<HttpResponseMessage> second = PostAsync(client, key, note);
        await WaitUntilAsync(
            async () => _probe.Runs(note) == 2 || await SomeoneWaitsForAnAdvisoryLockAsync(),
            "the second request to wait for the first or to run");
        _probe.OpenGate();

        using HttpResponseMessage firstResponse = await first;
        using HttpResponseMessage secondResponse = await second;

        Assert.Equal(HttpStatusCode.Created, firstResponse.StatusCode);
        Assert.Equal(firstResponse.StatusCode, secondResponse.StatusCode);
        Assert.Equal(await BodyAsync(firstResponse), await BodyAsync(secondResponse));
        Assert.Equal(1, _probe.Runs(note));
        Assert.Single(await OperationRowsAsync(note));
    }

    // B16 (details): a request that waited for a key whose first request failed runs the operation itself.
    [Fact]
    public async Task A_request_waiting_for_a_failed_one_runs_the_operation()
    {
        using AuthClient client = await SignedInClientAsync();
        string key = NewKey();
        string note = NewNote();
        _probe.CloseGate();

        Task<HttpResponseMessage> first = PostAsync(client, key, note, "rejected");
        await WaitUntilAsync(() => Task.FromResult(_probe.Runs(note) == 1), "the first request to reach the operation");
        Task<HttpResponseMessage> second = PostAsync(client, key, note, "rejected");
        await WaitUntilAsync(
            async () => _probe.Runs(note) == 2 || await SomeoneWaitsForAnAdvisoryLockAsync(),
            "the second request to wait for the first or to run");
        _probe.OpenGate();

        using HttpResponseMessage firstResponse = await first;
        using HttpResponseMessage secondResponse = await second;

        Assert.Equal(HttpStatusCode.UnprocessableEntity, firstResponse.StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, secondResponse.StatusCode);
        Assert.Equal(2, _probe.Runs(note));
    }

    // B16: the key and the operation are committed together. When saving the key fails, the
    // operation it belongs to is undone too.
    [Fact]
    public async Task When_saving_the_key_fails_the_operation_is_undone()
    {
        using AuthClient client = await SignedInClientAsync();
        string key = NewKey();
        string note = NewNote();
        await RefuseKeyAsync(key);
        try
        {
            using HttpResponseMessage response = await PostAsync(client, key, note);

            Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
            Assert.Equal(1, _probe.Runs(note));
            Assert.Empty(await OperationRowsAsync(note));
        }
        finally
        {
            await AllowKeysAsync();
        }
    }

    // B16: the key is required and must be a UUID.
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not-a-uuid")]
    [InlineData("12345")]
    public async Task A_missing_or_invalid_key_returns_key_required(string? key)
    {
        using AuthClient client = await SignedInClientAsync();
        string note = NewNote();

        using HttpResponseMessage response = await PostAsync(client, key, note);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("idempotency.key_required", await AuthClient.ProblemCodeAsync(response));
        Assert.Equal(0, _probe.Runs(note));
    }

    // B16: failures are not saved. A non-2xx response or an exception undoes the operation and the
    // key, so the same key runs again.
    [Theory]
    [InlineData("rejected", HttpStatusCode.UnprocessableEntity)]
    [InlineData("throws", HttpStatusCode.InternalServerError)]
    public async Task A_failed_operation_is_undone_and_its_key_can_be_tried_again(string outcome, HttpStatusCode status)
    {
        using AuthClient client = await SignedInClientAsync();
        string key = NewKey();
        string note = NewNote();

        using HttpResponseMessage first = await PostAsync(client, key, note, outcome);
        using HttpResponseMessage second = await PostAsync(client, key, note, outcome);

        Assert.Equal(status, first.StatusCode);
        Assert.Equal(status, second.StatusCode);
        Assert.Equal(2, _probe.Runs(note));
        Assert.Empty(await OperationRowsAsync(note));
    }

    // B16 (details): a repeated request still needs the CSRF token (B14).
    [Fact]
    public async Task A_repeated_request_without_csrf_token_is_refused()
    {
        using AuthClient client = await SignedInClientAsync();
        string key = NewKey();
        string note = NewNote();
        using HttpResponseMessage first = await PostAsync(client, key, note);
        Assert.Equal(HttpStatusCode.Created, first.StatusCode);

        using HttpResponseMessage repeated = await PostAsync(client, key, note, sendCsrf: false);

        Assert.Equal(HttpStatusCode.BadRequest, repeated.StatusCode);
        Assert.Equal("auth.csrf_invalid", await AuthClient.ProblemCodeAsync(repeated));
    }

    // B16 (details): a repeated request still needs a session.
    [Fact]
    public async Task A_repeated_request_without_session_is_refused()
    {
        AuthApi api = StartApi(configureServices: services => TestOperationEndpoints.AddTo(services, _probe));
        using AuthClient client = await SignedInClientAsync(api);
        string key = NewKey();
        string note = NewNote();
        using HttpResponseMessage first = await PostAsync(client, key, note);
        Assert.Equal(HttpStatusCode.Created, first.StatusCode);

        using AuthClient anonymous = api.CreateClient();
        using HttpResponseMessage repeated = await PostAsync(anonymous, key, note);

        Assert.Equal(HttpStatusCode.Unauthorized, repeated.StatusCode);
        Assert.Equal("auth.required", await AuthClient.ProblemCodeAsync(repeated));
    }

    private async Task<AuthClient> SignedInClientAsync(AuthApi? api = null)
    {
        await UserCommand.CreateUserAsync(Database);
        api ??= StartApi(configureServices: services => TestOperationEndpoints.AddTo(services, _probe));
        AuthClient client = api.CreateClient();
        await client.SignInAsync();
        return client;
    }

    private static async Task<HttpResponseMessage> PostAsync(
        AuthClient client,
        string? key,
        string note,
        string outcome = "ok",
        string route = TestOperationEndpoints.Route,
        bool sendCsrf = true)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, route)
        {
            Content = JsonContent.Create(new { note, outcome }),
        };
        if (key is not null)
        {
            request.Headers.TryAddWithoutValidation("Idempotency-Key", key);
        }

        if (sendCsrf)
        {
            request.Headers.Add(AuthClient.CsrfHeader, await client.GetCsrfTokenAsync());
        }

        return await client.Http.SendAsync(request, TestContext.Current.CancellationToken);
    }

    private async Task<IEnumerable<AuditRow>> OperationRowsAsync(string note)
    {
        IReadOnlyList<AuditRow> rows = await AuditLogRows.ReadAsync(Database, TestOperationEndpoints.Action);
        return rows.Where(row => row.EntityId == note);
    }

    /// <summary>A trigger, added by the superuser, that makes the database refuse to save this key.</summary>
    private async Task RefuseKeyAsync(string key)
    {
        await PostgresDatabase.ExecuteAsync(Database.SuperuserConnectionString, $$"""
            CREATE FUNCTION app.test_refuse_key() RETURNS trigger LANGUAGE plpgsql AS $$
            BEGIN
                IF NEW.key = '{{key}}' THEN
                    RAISE EXCEPTION 'test: saving this key fails';
                END IF;
                RETURN NEW;
            END
            $$;
            CREATE TRIGGER test_refuse_key BEFORE INSERT ON app.idempotency_keys
                FOR EACH ROW EXECUTE FUNCTION app.test_refuse_key();
            """);
    }

    private async Task AllowKeysAsync()
    {
        await PostgresDatabase.ExecuteAsync(Database.SuperuserConnectionString, """
            DROP TRIGGER IF EXISTS test_refuse_key ON app.idempotency_keys;
            DROP FUNCTION IF EXISTS app.test_refuse_key();
            """);
    }

    private Task<bool> SomeoneWaitsForAnAdvisoryLockAsync()
    {
        return PostgresDatabase.QueryScalarAsync<bool>(
            Database.SuperuserConnectionString,
            "SELECT count(*) > 0 FROM pg_locks WHERE locktype = 'advisory' AND NOT granted");
    }

    private static async Task WaitUntilAsync(Func<Task<bool>> condition, string what)
    {
        DateTime deadline = DateTime.UtcNow.AddSeconds(10);
        while (DateTime.UtcNow < deadline)
        {
            if (await condition())
            {
                return;
            }

            await Task.Delay(25, TestContext.Current.CancellationToken);
        }

        Assert.Fail($"Timed out waiting for {what}.");
    }

    private static Task<string> BodyAsync(HttpResponseMessage response)
    {
        return response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
    }

    private static string NewKey() => Guid.NewGuid().ToString();

    private static string NewNote() => Guid.NewGuid().ToString("N");
}
