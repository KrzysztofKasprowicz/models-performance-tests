namespace AzureOpenAiBenchmark;

public static class BenchmarkConfig
{
    public const int WarmupCallsPerModel = 1;
    public static readonly TimeSpan CallTimeout = TimeSpan.FromSeconds(25);

    /// <summary>
    /// Delay between starting successive test cells that share the same underlying deployment
    /// (same region + deployment name). Without this, all 6 cells for one deployment (3 reasoning efforts x 2 scenarios) fire
    /// their first calls in the same instant, competing for that one deployment's per-minute
    /// token quota right out of the gate.
    /// </summary>
    public static readonly TimeSpan DeploymentStartStagger = TimeSpan.FromMilliseconds(500);

    public static readonly string[] DeploymentNames =
    [
        "gpt-6-luna",
        "gpt-6.1-terra",
        "gpt-6-luna-global",
        "gpt-6.1-terra-global",
    ];

    public static readonly string[] ReasoningEfforts = ["none", "low", "medium"];

    public const int SingleTurnIterations = 12;
    public const int SingleTurnCallsPerIteration = 2;

    public const int MultiTurnIterations = 8;
    public const int MultiTurnCallsPerIteration = 1;

    public static (int Iterations, int CallsPerIteration) VolumeFor(BenchmarkScenario scenario) => scenario switch
    {
        BenchmarkScenario.SingleTurn => (SingleTurnIterations, SingleTurnCallsPerIteration),
        BenchmarkScenario.MultiTurn => (MultiTurnIterations, MultiTurnCallsPerIteration),
        _ => throw new InvalidOperationException($"Unknown scenario: {scenario}"),
    };

    public static int TurnsPerCall(BenchmarkScenario scenario) => scenario switch
    {
        BenchmarkScenario.SingleTurn => 1,
        BenchmarkScenario.MultiTurn => Prompts.MultiTurnUserMessages.Length,
        _ => throw new InvalidOperationException($"Unknown scenario: {scenario}"),
    };

    public static IEnumerable<BenchmarkCell> AllCells(IEnumerable<FoundryRegion> regions) =>
        from region in regions
        from deploymentName in DeploymentNames
        from reasoningEffort in ReasoningEfforts
        from scenario in Enum.GetValues<BenchmarkScenario>()
        select new BenchmarkCell(region.Name, deploymentName, reasoningEffort, scenario);
}
