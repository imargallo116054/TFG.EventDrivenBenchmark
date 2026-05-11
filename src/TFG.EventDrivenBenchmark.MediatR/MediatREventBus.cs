using MediatR;
using TFG.EventDrivenBenchmark.Core;

namespace TFG.EventDrivenBenchmark.MediatR;

public class MediatREventBus : IEventBus
{
    private readonly IMediator _mediator;

    public MediatREventBus(IMediator mediator)
    {
        _mediator = mediator;
    }

    public async Task PublishAsync<T>(T @event, CancellationToken cancellationToken = default)
        where T : class
    {
        if (@event is OrderCreatedEvent orderEvent)
        {
            await _mediator.Publish(new OrderCreatedNotification { Event = orderEvent }, cancellationToken);
        }
    }
}
