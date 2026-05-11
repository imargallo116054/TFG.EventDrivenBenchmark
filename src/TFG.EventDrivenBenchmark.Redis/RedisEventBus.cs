using System.Text.Json;
using StackExchange.Redis;
using TFG.EventDrivenBenchmark.Core;

namespace TFG.EventDrivenBenchmark.Redis;

public class RedisEventBus : IEventBus
{
    private readonly ISubscriber _subscriber;
    public const string Channel = "orders";

    public RedisEventBus(IConnectionMultiplexer connection)
    {
        _subscriber = connection.GetSubscriber();
    }

    public async Task PublishAsync<T>(T @event, CancellationToken cancellationToken = default)
        where T : class
    {
        var json = JsonSerializer.Serialize(@event);
        await _subscriber.PublishAsync(RedisChannel.Literal(Channel), json);
    }
}
