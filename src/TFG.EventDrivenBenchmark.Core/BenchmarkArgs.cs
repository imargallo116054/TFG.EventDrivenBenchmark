namespace TFG.EventDrivenBenchmark.Core;

public enum ScenarioType { Normal, Failure }
public enum RunMode { Both, Producer, Consumer }

public class BenchmarkArgs
{
    public ScenarioType Scenario { get; init; } = ScenarioType.Normal;
    public RunMode Mode { get; init; } = RunMode.Both;
    public int Count { get; init; } = 100;
    public int Run { get; init; } = 1;
    public string? Output { get; init; }

    public static BenchmarkArgs Parse(string[] args)
    {
        var scenario = ScenarioType.Normal;
        var mode = RunMode.Both;
        var count = 1000;
        var run = 1;
        string? output = null;

        for (int i = 0; i < args.Length - 1; i++)
        {
            switch (args[i])
            {
                case "--scenario":
                    scenario = args[i + 1].ToLowerInvariant() == "failure"
                        ? ScenarioType.Failure
                        : ScenarioType.Normal;
                    break;
                case "--mode":
                    mode = args[i + 1].ToLowerInvariant() switch
                    {
                        "producer" => RunMode.Producer,
                        "consumer" => RunMode.Consumer,
                        _ => RunMode.Both
                    };
                    break;
                case "--count":
                    int.TryParse(args[i + 1], out count);
                    break;
                case "--run":
                    int.TryParse(args[i + 1], out run);
                    break;
                case "--output":
                    output = args[i + 1];
                    break;
            }
        }

        return new BenchmarkArgs
        {
            Scenario = scenario,
            Mode = mode,
            Count = count,
            Run = run,
            Output = output
        };
    }
}
