using EasyNetQ;
using TFG.EventDrivenBenchmark.Core;
using TFG.EventDrivenBenchmark.RabbitMQ;

const string ConnectionString = "host=localhost";
const string ExchangeName = "orders";

var parsedArgs = BenchmarkArgs.Parse(args);
Console.WriteLine($"[RabbitMQ] Escenario={parsedArgs.Scenario} Modo={parsedArgs.Mode} Count={parsedArgs.Count} Run={parsedArgs.Run}");

if (parsedArgs.Scenario == ScenarioType.Normal)
    await RunNormalAsync(parsedArgs);
else
    await RunFailureAsync(parsedArgs);

// ---------------------------------------------------------------------------

static async Task RunNormalAsync(BenchmarkArgs args)
{
    const string arch = "RabbitMQ";

    // Cola única por volumen+iteración → sin mensajes sobrantes de ejecuciones anteriores
    string queueName = $"orders-normal-{args.Count}-run{args.Run}";

    using var bus = RabbitHutch.CreateBus(ConnectionString);
    var adv = bus.Advanced;

    var exchange = await adv.ExchangeDeclareAsync(ExchangeName, "fanout");
    // autoDelete: la cola se borra al desconectar el consumer → sin huérfanas entre runs
    var queue = await adv.QueueDeclareAsync(queueName, durable: false, exclusive: false, autoDelete: true);
    await adv.BindAsync(exchange, queue, routingKey: "");

    var consumer = new RabbitMQConsumer();
    consumer.Subscribe(adv, queue, args.Count);

    await Task.Delay(100);

    var eventBus = new RabbitMQEventBus(adv, exchange);
    var orders = EventGenerator.GenerateOrders(args.Count).ToList();

    long startTicks = DateTime.UtcNow.Ticks;

    foreach (var order in orders)
    {
        order.PublishTimestampTicks = DateTime.UtcNow.Ticks;
        await eventBus.PublishAsync(order);
    }

    await consumer.WaitForAllAsync(TimeSpan.FromSeconds(60));
    long endTicks = DateTime.UtcNow.Ticks;

    var results = consumer.GetResults();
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
    const string arch = "RabbitMQ";

    // Cola fija compartida entre producer y consumer del escenario de fallo
    const string failureQueueName = "orders-failure";
    string failurePath = args.Output ?? $"results/{arch}_failure_{args.Count}_run{args.Run}.csv";

    if (args.Mode == RunMode.Producer)
    {
        using var bus = RabbitHutch.CreateBus(ConnectionString);
        var adv = bus.Advanced;

        var exchange = await adv.ExchangeDeclareAsync(ExchangeName, "fanout");
        var queue = await adv.QueueDeclareAsync(failureQueueName);
        await adv.BindAsync(exchange, queue, routingKey: "");

        // Limpiar mensajes de ejecuciones anteriores si los hubiera
        await adv.QueuePurgeAsync(failureQueueName);

        var eventBus = new RabbitMQEventBus(adv, exchange);
        var orders = EventGenerator.GenerateOrders(args.Count).ToList();

        foreach (var order in orders)
        {
            order.PublishTimestampTicks = DateTime.UtcNow.Ticks;
            await eventBus.PublishAsync(order);
        }

        Console.WriteLine($"[{arch}] Publicados {args.Count} eventos. Mensajes encolados (RabbitMQ los persiste).");

        // CSV parcial: el consumer lo sobreescribirá con el recuento real
        await CsvExporter.ExportFailureAsync(failurePath, arch, args.Count, 0);
        Console.WriteLine($"[{arch}] CSV parcial escrito: {failurePath}");
    }
    else if (args.Mode == RunMode.Consumer)
    {
        using var bus = RabbitHutch.CreateBus(ConnectionString);
        var adv = bus.Advanced;

        var exchange = await adv.ExchangeDeclareAsync(ExchangeName, "fanout");
        var queue = await adv.QueueDeclareAsync(failureQueueName);
        await adv.BindAsync(exchange, queue, routingKey: "");

        var consumer = new RabbitMQConsumer();
        consumer.Subscribe(adv, queue, args.Count);

        Console.WriteLine($"[{arch}] Suscriptor activo. Los mensajes encolados llegarán de inmediato...");
        await consumer.WaitForAllAsync(TimeSpan.FromSeconds(10));

        var results = consumer.GetResults();

        Console.WriteLine($"[{arch}] Eventos recibidos: {results.Count}/{args.Count} (RabbitMQ persiste mensajes en cola)");

        await CsvExporter.ExportFailureAsync(failurePath, arch, args.Count, results.Count);
        Console.WriteLine($"[{arch}] CSV escrito: {failurePath}");
    }
}
