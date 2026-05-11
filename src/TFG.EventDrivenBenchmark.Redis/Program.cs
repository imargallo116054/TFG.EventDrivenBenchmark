using StackExchange.Redis;
using TFG.EventDrivenBenchmark.Core;
using TFG.EventDrivenBenchmark.Redis;

const string Architecture = "Redis";
const string ConnectionString = "localhost:6379";

var parsedArgs = BenchmarkArgs.Parse(args);
Console.WriteLine($"[{Architecture}] Escenario={parsedArgs.Scenario} Modo={parsedArgs.Mode} Count={parsedArgs.Count} Run={parsedArgs.Run}");

if (parsedArgs.Scenario == ScenarioType.Normal)
    await RunNormalAsync(parsedArgs);
else
    await RunFailureAsync(parsedArgs);

static async Task RunNormalAsync(BenchmarkArgs args)
{
    const string arch = "Redis";
    var connection = await ConnectionMultiplexer.ConnectAsync(ConnectionString);

    var subscriber = new RedisSubscriber(connection);
    await subscriber.SubscribeAsync(args.Count);

    // Breve pausa para asegurar que la suscripción está activa antes de publicar
    await Task.Delay(100);

    var eventBus = new RedisEventBus(connection);
    var orders = EventGenerator.GenerateOrders(args.Count).ToList();

    long startTicks = DateTime.UtcNow.Ticks;

    foreach (var order in orders)
    {
        order.PublishTimestampTicks = DateTime.UtcNow.Ticks;
        await eventBus.PublishAsync(order);
    }

    // Esperar a que lleguen todos los eventos (máximo 60 segundos)
    await subscriber.WaitForAllAsync(TimeSpan.FromSeconds(60));
    long endTicks = DateTime.UtcNow.Ticks;

    await subscriber.UnsubscribeAsync();
    await connection.CloseAsync();

    var results = subscriber.GetResults();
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
    const string arch = "Redis";
    string failurePath = args.Output ?? $"results/{arch}_failure_{args.Count}_run{args.Run}.csv";

    if (args.Mode == RunMode.Producer)
    {
        // Publica sin suscriptor activo → Redis descarta los mensajes (sin persistencia)
        var connection = await ConnectionMultiplexer.ConnectAsync(ConnectionString);
        var eventBus = new RedisEventBus(connection);
        var orders = EventGenerator.GenerateOrders(args.Count).ToList();

        foreach (var order in orders)
        {
            order.PublishTimestampTicks = DateTime.UtcNow.Ticks;
            await eventBus.PublishAsync(order);
        }

        await connection.CloseAsync();
        Console.WriteLine($"[{arch}] Publicados {args.Count} eventos sin suscriptor. Redis los descarta (sin persistencia).");
        await CsvExporter.ExportFailureAsync(failurePath, arch, args.Count, 0);
        Console.WriteLine($"[{arch}] CSV escrito: {failurePath}");
    }
    else if (args.Mode == RunMode.Consumer)
    {
        // Se suscribe y espera 10 segundos; el producer ya terminó → 0 eventos recibidos
        var connection = await ConnectionMultiplexer.ConnectAsync(ConnectionString);
        var subscriber = new RedisSubscriber(connection);
        await subscriber.SubscribeAsync(args.Count);

        Console.WriteLine($"[{arch}] Suscriptor activo. Esperando eventos durante 10 segundos...");
        await subscriber.WaitForAllAsync(TimeSpan.FromSeconds(10));

        var results = subscriber.GetResults();
        await subscriber.UnsubscribeAsync();
        await connection.CloseAsync();

        Console.WriteLine($"[{arch}] Eventos recibidos tras espera: {results.Count} (esperado: 0, sin persistencia)");
        await CsvExporter.ExportFailureAsync(failurePath, arch, args.Count, results.Count);
        Console.WriteLine($"[{arch}] CSV escrito: {failurePath}");
    }
}
