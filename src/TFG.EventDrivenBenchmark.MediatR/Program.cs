using Microsoft.Extensions.DependencyInjection;
using TFG.EventDrivenBenchmark.Core;
using TFG.EventDrivenBenchmark.MediatR;

const string Architecture = "MediatR";
var parsedArgs = BenchmarkArgs.Parse(args);

Console.WriteLine($"[{Architecture}] Escenario={parsedArgs.Scenario} Modo={parsedArgs.Mode} Count={parsedArgs.Count} Run={parsedArgs.Run}");

if (parsedArgs.Scenario == ScenarioType.Normal)
    await RunNormalAsync(parsedArgs);
else
    await RunFailureAsync(parsedArgs);

static async Task RunNormalAsync(BenchmarkArgs args)
{
    var sample = EventGenerator.GenerateOrders(1).First();
    sample.PublishTimestampTicks = DateTime.UtcNow.Ticks;
    var json = System.Text.Json.JsonSerializer.Serialize(sample);
    Console.WriteLine($"Tamaño del payload JSON: {System.Text.Encoding.UTF8.GetByteCount(json)} bytes");
    Console.WriteLine($"JSON completo: {json}");
    return; // para que termine antes de hacer el experimento
    const string arch = "MediatR";

    var services = new ServiceCollection();
    services.AddLogging();
    services.AddSingleton<ResultsCollector>();
    services.AddMediatR(cfg => cfg.RegisterServicesFromAssembly(typeof(OrderCreatedHandler).Assembly));
    var provider = services.BuildServiceProvider();

    var mediator = provider.GetRequiredService<global::MediatR.IMediator>();
    var eventBus = new MediatREventBus(mediator);
    var collector = provider.GetRequiredService<ResultsCollector>();
    var orders = EventGenerator.GenerateOrders(args.Count).ToList();

    long startTicks = DateTime.UtcNow.Ticks;

    foreach (var order in orders)
    {
        order.PublishTimestampTicks = DateTime.UtcNow.Ticks;
        await eventBus.PublishAsync(order);
    }

    long endTicks = DateTime.UtcNow.Ticks;

    var results = collector.GetAll();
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
    const string arch = "MediatR";
    string failurePath = args.Output ?? $"results/{arch}_failure_{args.Count}_run{args.Run}.csv";

    if (args.Mode == RunMode.Consumer)
    {
        Console.WriteLine($"[{arch}] Modo consumer: MediatR es in-process, no hay broker externo. Sin eventos que recibir.");
        await CsvExporter.ExportFailureAsync(failurePath, arch, 0, 0);
        Console.WriteLine($"[{arch}] CSV escrito: {failurePath}");
        return;
    }

    // Modo producer (o both): registra MediatR sin el handler → eventos se descartan
    var services = new ServiceCollection();
    services.AddLogging();
    // Escaneamos el assembly de Core (sin handlers MediatR) → 0 handlers registrados
    services.AddMediatR(cfg => cfg.RegisterServicesFromAssembly(typeof(OrderCreatedEvent).Assembly));
    var provider = services.BuildServiceProvider();
    var mediator = provider.GetRequiredService<global::MediatR.IMediator>();
    var eventBus = new MediatREventBus(mediator);

    var orders = EventGenerator.GenerateOrders(args.Count).ToList();

    foreach (var order in orders)
    {
        order.PublishTimestampTicks = DateTime.UtcNow.Ticks;
        await eventBus.PublishAsync(order);
    }

    Console.WriteLine($"[{arch}] Publicados {args.Count} eventos sin handler activo. Entregados: 0");
    await CsvExporter.ExportFailureAsync(failurePath, arch, args.Count, 0);
    Console.WriteLine($"[{arch}] CSV escrito: {failurePath}");
}
