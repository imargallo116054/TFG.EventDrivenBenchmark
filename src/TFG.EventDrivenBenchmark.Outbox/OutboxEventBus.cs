using System.Text.Json;
using Npgsql;
using TFG.EventDrivenBenchmark.Core;

namespace TFG.EventDrivenBenchmark.Outbox;

public class OutboxEventBus : IEventBus
{
    private readonly string _connectionString;

    public OutboxEventBus(string connectionString)
    {
        _connectionString = connectionString;
    }

    public async Task PublishAsync<T>(T @event, CancellationToken cancellationToken = default)
        where T : class
    {
        string payload = JsonSerializer.Serialize(@event);
        string eventType = typeof(T).Name;

        await using var conn = new NpgsqlConnection(_connectionString);
        await conn.OpenAsync(cancellationToken);

        await using var cmd = new NpgsqlCommand(
            "INSERT INTO outbox_messages (event_type, payload) VALUES (@type, @payload::jsonb)",
            conn);
        cmd.Parameters.AddWithValue("type", eventType);
        cmd.Parameters.AddWithValue("payload", payload);

        await cmd.ExecuteNonQueryAsync(cancellationToken);
    }
}
