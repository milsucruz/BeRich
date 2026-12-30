using System.Text.Json;

using BeRich.IntegrationTests.Database;

using Npgsql;

namespace BeRich.IntegrationTests.Common;

/// <summary>A row of app.audit_log, as the superuser reads it.</summary>
public sealed record AuditRow(string Actor, string Action, string Entity, string EntityId, string Changes)
{
    public string? Reason => JsonDocument.Parse(Changes).RootElement.TryGetProperty("reason", out JsonElement reason)
        ? reason.GetString()
        : null;

    /// <summary>Every column as text, to check that no secret leaked into any of them.</summary>
    public string AllText => string.Join('|', Actor, Action, Entity, EntityId, Changes);
}

public static class AuditLogRows
{
    /// <summary>
    /// Rows in the order they were written: by time, then by the transaction that wrote them, since the
    /// fake clock gives the records of one request the same time.
    /// </summary>
    public static async Task<IReadOnlyList<AuditRow>> ReadAsync(PostgresDatabase database, string? action = null)
    {
        await using var connection = new NpgsqlConnection(database.SuperuserConnectionString);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = new NpgsqlCommand(
            """
            SELECT actor, action, entity, entity_id, changes::text
            FROM app.audit_log
            WHERE @action::text IS NULL OR action = @action
            ORDER BY occurred_at, xmin::text::bigint
            """,
            connection);
        command.Parameters.AddWithValue("action", (object?)action ?? DBNull.Value);

        var rows = new List<AuditRow>();
        await using NpgsqlDataReader reader = await command.ExecuteReaderAsync(TestContext.Current.CancellationToken);
        while (await reader.ReadAsync(TestContext.Current.CancellationToken))
        {
            rows.Add(new AuditRow(reader.GetString(0), reader.GetString(1), reader.GetString(2), reader.GetString(3), reader.GetString(4)));
        }

        return rows;
    }
}
