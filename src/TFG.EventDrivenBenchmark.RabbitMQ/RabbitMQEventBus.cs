using EasyNetQ;
using EasyNetQ.Topology;
using CoreBus = TFG.EventDrivenBenchmark.Core.IEventBus;

namespace TFG.EventDrivenBenchmark.RabbitMQ;

public class RabbitMQEventBus : CoreBus
{
    private readonly IAdvancedBus _bus;
    private readonly Exchange _exchange;

    public RabbitMQEventBus(IAdvancedBus bus, Exchange exchange)
    {
        _bus = bus;
        _exchange = exchange;
    }

    public async Task PublishAsync<T>(T @event, CancellationToken cancellationToken = default)
        where T : class
    {
        var message = new Message<T>(@event);
        await _bus.PublishAsync(_exchange, routingKey: "", mandatory: false, message, cancellationToken);
    }
}
