using System.Collections.Concurrent;
using System.Text.Json;
using StackExchange.Redis;
using TFG.EventDrivenBenchmark.Core;

namespace TFG.EventDrivenBenchmark.Redis;

public class RedisSubscriber
{
    private readonly ISubscriber _subscriber;
    private readonly ConcurrentBag<(Guid EventId, long PublishTicks, long ReceiveTicks)> _results = new();
    private TaskCompletionSource _allReceived = new();
    private int _expectedCount;

    public RedisSubscriber(IConnectionMultiplexer connection)
    {
        _subscriber = connection.GetSubscriber();
    }

    public async Task SubscribeAsync(int expectedCount)
    {
        _expectedCount = expectedCount;
        _allReceived = new TaskCompletionSource();

        await _subscriber.SubscribeAsync(RedisChannel.Literal(RedisEventBus.Channel), (_, message) =>
        {
            long receiveTicks = DateTime.UtcNow.Ticks;

            var order = JsonSerializer.Deserialize<OrderCreatedEvent>((string)message!);
            if (order is null) return;

            _results.Add((order.OrderId, order.PublishTimestampTicks, receiveTicks));

            if (_results.Count >= _expectedCount)
                _allReceived.TrySetResult();
        });
    }

    public async Task WaitForAllAsync(TimeSpan timeout)
        => await Task.WhenAny(_allReceived.Task, Task.Delay(timeout));

    public async Task UnsubscribeAsync()
        => await _subscriber.UnsubscribeAsync(RedisChannel.Literal(RedisEventBus.Channel));

    public IReadOnlyList<(Guid EventId, long PublishTicks, long ReceiveTicks)> GetResults()
        => _results.ToArray();
}
