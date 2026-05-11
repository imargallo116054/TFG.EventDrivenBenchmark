namespace TFG.EventDrivenBenchmark.Core;

public interface IEventBus
{
    Task PublishAsync<T>(T @event, CancellationToken cancellationToken = default)
        where T : class;
}
