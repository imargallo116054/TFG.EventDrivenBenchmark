using System.Globalization;
using System.Text;

namespace TFG.EventDrivenBenchmark.Core;

public static class CsvExporter
{
    public static async Task ExportLatencyAsync(
        string filePath,
        IEnumerable<(Guid EventId, long PublishTicks, long ReceiveTicks)> data)
    {
        var sb = new StringBuilder();
        sb.AppendLine("event_id,publish_timestamp_ticks,receive_timestamp_ticks,latency_ms");

        foreach (var (eventId, publishTicks, receiveTicks) in data)
        {
            var latencyMs = (receiveTicks - publishTicks) / (double)TimeSpan.TicksPerMillisecond;
            sb.AppendLine(string.Create(CultureInfo.InvariantCulture,
                $"{eventId},{publishTicks},{receiveTicks},{latencyMs:F4}"));
        }

        Directory.CreateDirectory(Path.GetDirectoryName(filePath)!);
        await File.WriteAllTextAsync(filePath, sb.ToString());
    }

    public static async Task ExportThroughputAsync(
        string filePath,
        string architecture,
        int totalEvents,
        double totalTimeMs,
        double throughputPerSec,
        double meanLatencyMs,
        double medianLatencyMs,
        double p99LatencyMs)
    {
        var sb = new StringBuilder();
        sb.AppendLine("architecture,total_events,total_time_ms,throughput_per_sec,mean_latency_ms,median_latency_ms,p99_latency_ms");
        sb.AppendLine(string.Create(CultureInfo.InvariantCulture,
            $"{architecture},{totalEvents},{totalTimeMs:F2},{throughputPerSec:F2},{meanLatencyMs:F4},{medianLatencyMs:F4},{p99LatencyMs:F4}"));

        Directory.CreateDirectory(Path.GetDirectoryName(filePath)!);
        await File.WriteAllTextAsync(filePath, sb.ToString());
    }

    public static async Task ExportFailureAsync(
        string filePath,
        string architecture,
        int eventsPublished,
        int eventsReceived)
    {
        var deliveryRate = eventsPublished == 0 ? 0 : (eventsReceived * 100.0 / eventsPublished);
        var sb = new StringBuilder();
        sb.AppendLine("architecture,events_published,events_received,delivery_rate_percent");
        sb.AppendLine(string.Create(CultureInfo.InvariantCulture,
            $"{architecture},{eventsPublished},{eventsReceived},{deliveryRate:F2}"));

        Directory.CreateDirectory(Path.GetDirectoryName(filePath)!);
        await File.WriteAllTextAsync(filePath, sb.ToString());
    }
}
