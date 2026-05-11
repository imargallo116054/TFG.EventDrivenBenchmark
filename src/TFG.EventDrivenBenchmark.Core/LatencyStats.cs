namespace TFG.EventDrivenBenchmark.Core;

public static class LatencyStats
{
    public static (double Mean, double Median, double P99) Compute(IList<double> latenciesMs)
    {
        if (latenciesMs.Count == 0)
            return (0, 0, 0);

        var sorted = latenciesMs.OrderBy(x => x).ToList();
        var mean = sorted.Average();
        var median = Percentile(sorted, 0.50);
        var p99 = Percentile(sorted, 0.99);

        return (mean, median, p99);
    }

    private static double Percentile(List<double> sorted, double p)
    {
        double index = p * (sorted.Count - 1);
        int lower = (int)index;
        int upper = Math.Min(lower + 1, sorted.Count - 1);
        double fraction = index - lower;
        return sorted[lower] + fraction * (sorted[upper] - sorted[lower]);
    }
}
