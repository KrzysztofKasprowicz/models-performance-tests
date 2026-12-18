namespace AzureOpenAiBenchmark;

public interface IModelInvoker
{
    string Region { get; }
    string Deployment { get; }
    string ReasoningEffort { get; }
    BenchmarkScenario Scenario { get; }

    Task<IReadOnlyList<CallResult>> MeasureAsync(CancellationToken cancellationToken);
}
