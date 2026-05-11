using MediatR;

namespace TFG.EventDrivenBenchmark.MediatR;

public class OrderCreatedHandler : INotificationHandler<OrderCreatedNotification>
{
    private readonly ResultsCollector _collector;

    public OrderCreatedHandler(ResultsCollector collector)
    {
        _collector = collector;
    }

    public Task Handle(OrderCreatedNotification notification, CancellationToken cancellationToken)
    {
        // 1. Captura el tiempo de llegada INMEDIATAMENTE
        long receiveTicks = DateTime.UtcNow.Ticks;

        // 2. Registra los datos útiles para el análisis (id, timestamp de publicación, timestamp de llegada)
        _collector.Add(
            notification.Event.OrderId,
            notification.Event.PublishTimestampTicks,
            receiveTicks
        );

        //No es necesario await porque MediatR guarda en memoria el resultado de la tarea, y no hay operaciones asíncronas reales aquí.
        return Task.CompletedTask;
    }
}
