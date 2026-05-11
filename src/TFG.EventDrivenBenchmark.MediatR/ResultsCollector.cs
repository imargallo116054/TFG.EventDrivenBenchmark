using System.Collections.Concurrent;

namespace TFG.EventDrivenBenchmark.MediatR;

public class ResultsCollector
{
    private readonly ConcurrentBag<(Guid EventId, long PublishTicks, long ReceiveTicks)> _results = new();

    public void Add(Guid eventId, long publishTicks, long receiveTicks)
        => _results.Add((eventId, publishTicks, receiveTicks));

    public IReadOnlyList<(Guid EventId, long PublishTicks, long ReceiveTicks)> GetAll()
        => _results.ToArray();
}
