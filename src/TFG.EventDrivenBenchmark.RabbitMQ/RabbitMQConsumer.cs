using System.Collections.Concurrent;
using EasyNetQ;
using EasyNetQ.Topology;
using TFG.EventDrivenBenchmark.Core;

namespace TFG.EventDrivenBenchmark.RabbitMQ;

public class RabbitMQConsumer
{
    private readonly ConcurrentBag<(Guid EventId, long PublishTicks, long ReceiveTicks)> _results = new();
    private TaskCompletionSource _allReceived = new();
    private int _expectedCount;
    private IDisposable? _subscription;

    public void Subscribe(IAdvancedBus bus, Queue queue, int expectedCount)
    {
        _expectedCount = expectedCount;
        _allReceived = new TaskCompletionSource();

        _subscription = bus.Consume<OrderCreatedEvent>(queue, (message, _) =>
        {
            long receiveTicks = DateTime.UtcNow.Ticks;
            var order = message.Body;
            _results.Add((order.OrderId, order.PublishTimestampTicks, receiveTicks));

            if (_results.Count >= _expectedCount)
                _allReceived.TrySetResult();
        });
    }

    public async Task WaitForAllAsync(TimeSpan timeout)
        => await Task.WhenAny(_allReceived.Task, Task.Delay(timeout));

    public void Unsubscribe() => _subscription?.Dispose();

    public IReadOnlyList<(Guid EventId, long PublishTicks, long ReceiveTicks)> GetResults()
        => _results.ToArray();
}
