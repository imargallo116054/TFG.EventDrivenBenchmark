using Npgsql;
using TFG.EventDrivenBenchmark.Core;
using TFG.EventDrivenBenchmark.Outbox;

const string Architecture = "Outbox";
const string ConnectionString = "Host=localhost;Username=tfg;Password=tfg;Database=eventdriven";

var parsedArgs = BenchmarkArgs.Parse(args);
Console.WriteLine($"[{Architecture}] Escenario={parsedArgs.Scenario} Modo={parsedArgs.Mode} Count={parsedArgs.Count} Run={parsedArgs.Run}");

if (parsedArgs.Scenario == ScenarioType.Normal)
    await RunNormalAsync(parsedArgs);
else
    await RunFailureAsync(parsedArgs);

// ---------------------------------------------------------------------------

static async Task RunNormalAsync(BenchmarkArgs args)
{
    const string arch = "Outbox";

    // Limpiar la tabla antes de empezar: evita arrastrar mensajes de runs anteriores
    await TruncateOutboxAsync();

    // Worker de polling: intervalo 50 ms, lee hasta 200 filas por batch
    var worker = new OutboxWorker(ConnectionString, TimeSpan.FromMilliseconds(50), batchSize: 200);
    worker.Start(args.Count);

    // Pequeña pausa para asegurar que el worker está en su primer poll
    await Task.Delay(100);

    var eventBus = new OutboxEventBus(ConnectionString);
    var orders = EventGenerator.GenerateOrders(args.Count).ToList();

    long startTicks = DateTime.UtcNow.Ticks;

    foreach (var order in orders)
    {
        order.PublishTimestampTicks = DateTime.UtcNow.Ticks;
        await eventBus.PublishAsync(order);
    }

    // Espera hasta 120 s: el worker puede tardar (polling + batches) para 10k eventos
    await worker.WaitForAllAsync(TimeSpan.FromSeconds(120));
    long endTicks = DateTime.UtcNow.Ticks;

    await worker.StopAsync();

    var results = worker.GetResults();
    Console.WriteLine($"[{arch}] Eventos recibidos: {results.Count}/{args.Count}");

    var latenciesMs = results
        .Select(r => (r.ReceiveTicks - r.PublishTicks) / (double)TimeSpan.TicksPerMillisecond)
        .ToList();

    var (mean, median, p99) = LatencyStats.Compute(latenciesMs);
    double totalTimeMs = (endTicks - startTicks) / (double)TimeSpan.TicksPerMillisecond;
    double throughput = args.Count / (totalTimeMs / 1000.0);

    Console.WriteLine($"[{arch}] Latencia media={mean:F4}ms  mediana={median:F4}ms  p99={p99:F4}ms");
    Console.WriteLine($"[{arch}] Throughput={throughput:F2} eventos/s  TiempoTotal={totalTimeMs:F2}ms");

    string latencyPath = args.Output ?? $"results/{arch}_normal_{args.Count}_run{args.Run}.csv";
    string throughputPath = $"results/{arch}_throughput_{args.Count}_run{args.Run}.csv";

    await CsvExporter.ExportLatencyAsync(latencyPath, results);
    await CsvExporter.ExportThroughputAsync(throughputPath, arch, args.Count, totalTimeMs, throughput, mean, median, p99);

    Console.WriteLine($"[{arch}] CSVs escritos: {latencyPath} | {throughputPath}");
}

static async Task RunFailureAsync(BenchmarkArgs args)
{
    const string arch = "Outbox";
    string failurePath = args.Output ?? $"results/{arch}_failure_{args.Count}_run{args.Run}.csv";

    if (args.Mode == RunMode.Producer)
    {
        // Limpiar la tabla para que el consumer encuentre solo los eventos de esta iteración
        await TruncateOutboxAsync();

        var eventBus = new OutboxEventBus(ConnectionString);
        var orders = EventGenerator.GenerateOrders(args.Count).ToList();

        foreach (var order in orders)
        {
            order.PublishTimestampTicks = DateTime.UtcNow.Ticks;
            await eventBus.PublishAsync(order);
        }

        Console.WriteLine($"[{arch}] Publicados {args.Count} eventos. Filas persisten en la tabla outbox_messages.");

        // CSV parcial: el consumer lo sobreescribirá con el recuento real recibido
        await CsvExporter.ExportFailureAsync(failurePath, arch, args.Count, 0);
        Console.WriteLine($"[{arch}] CSV parcial escrito: {failurePath}");
    }
    else if (args.Mode == RunMode.Consumer)
    {
        var worker = new OutboxWorker(ConnectionString, TimeSpan.FromMilliseconds(50), batchSize: 200);
        worker.Start(args.Count);

        Console.WriteLine($"[{arch}] Worker activo. Las filas pendientes en la tabla deberían llegar de inmediato...");
        await worker.WaitForAllAsync(TimeSpan.FromSeconds(10));

        await worker.StopAsync();

        var results = worker.GetResults();
        Console.WriteLine($"[{arch}] Eventos recibidos: {results.Count}/{args.Count} (PostgreSQL persiste las filas hasta que el worker las marca procesadas)");

        await CsvExporter.ExportFailureAsync(failurePath, arch, args.Count, results.Count);
        Console.WriteLine($"[{arch}] CSV escrito: {failurePath}");
    }
}

static async Task TruncateOutboxAsync()
{
    await using var conn = new NpgsqlConnection(ConnectionString);
    await conn.OpenAsync();
    await using var cmd = new NpgsqlCommand("TRUNCATE outbox_messages", conn);
    await cmd.ExecuteNonQueryAsync();
}
