using System.Collections.Concurrent;
using System.Text.Json;
using Npgsql;
using TFG.EventDrivenBenchmark.Core;

namespace TFG.EventDrivenBenchmark.Outbox;

public class OutboxWorker
{
    private readonly string _connectionString;
    private readonly TimeSpan _pollingInterval;
    private readonly int _batchSize;
    private readonly ConcurrentBag<(Guid EventId, long PublishTicks, long ReceiveTicks)> _results = new();
    private TaskCompletionSource _allReceived = new();
    private CancellationTokenSource? _cts;
    private Task? _loopTask;
    private int _expectedCount;

    public OutboxWorker(string connectionString, TimeSpan pollingInterval, int batchSize)
    {
        _connectionString = connectionString;
        _pollingInterval = pollingInterval;
        _batchSize = batchSize;
    }

    public void Start(int expectedCount)
    {
        _expectedCount = expectedCount;
        _allReceived = new TaskCompletionSource();
        _cts = new CancellationTokenSource();
        _loopTask = Task.Run(() => PollLoopAsync(_cts.Token));
    }

    private async Task PollLoopAsync(CancellationToken ct)
    {
        await using var conn = new NpgsqlConnection(_connectionString);
        await conn.OpenAsync(ct);

        while (!ct.IsCancellationRequested)
        {
            var batch = await ReadBatchAsync(conn, ct);

            if (batch.Count == 0)
            {
                try { await Task.Delay(_pollingInterval, ct); }
                catch (OperationCanceledException) { break; }
                continue;
            }

            foreach (var r in batch)
                _results.Add(r);

            if (_results.Count >= _expectedCount)
            {
                _allReceived.TrySetResult();
                break;
            }
        }
    }

    private async Task<List<(Guid EventId, long PublishTicks, long ReceiveTicks)>> ReadBatchAsync(NpgsqlConnection conn, CancellationToken ct)
    {
        const string sql =
            "UPDATE outbox_messages SET is_processed = TRUE, processed_at = NOW() " +
            "WHERE id IN (SELECT id FROM outbox_messages WHERE is_processed = FALSE " +
            "             ORDER BY created_at LIMIT @limit FOR UPDATE SKIP LOCKED) " +
            "RETURNING payload";

        await using var cmd = new NpgsqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("limit", _batchSize);

        await using var reader = await cmd.ExecuteReaderAsync(ct);

        // Tick del momento en que el worker ha "recibido" este lote (post-UPDATE)
        long receiveTicks = DateTime.UtcNow.Ticks;

        var list = new List<(Guid EventId, long PublishTicks, long ReceiveTicks)>();
        while (await reader.ReadAsync(ct))
        {
            string payload = reader.GetString(0);
            var order = JsonSerializer.Deserialize<OrderCreatedEvent>(payload);
            if (order is null) continue;
            list.Add((order.OrderId, order.PublishTimestampTicks, receiveTicks));
        }
        return list;
    }

    public async Task WaitForAllAsync(TimeSpan timeout)
        => await Task.WhenAny(_allReceived.Task, Task.Delay(timeout));

    public async Task StopAsync()
    {
        _cts?.Cancel();
        try
        {
            if (_loopTask is not null) await _loopTask;
        }
        catch (OperationCanceledException) { }
    }

    public IReadOnlyList<(Guid EventId, long PublishTicks, long ReceiveTicks)> GetResults()
        => _results.ToArray();
}
