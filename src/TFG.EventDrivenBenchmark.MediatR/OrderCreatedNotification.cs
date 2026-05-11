using MediatR;
using TFG.EventDrivenBenchmark.Core;

namespace TFG.EventDrivenBenchmark.MediatR;

public class OrderCreatedNotification : INotification
{
    public OrderCreatedEvent Event { get; init; } = null!;
}
