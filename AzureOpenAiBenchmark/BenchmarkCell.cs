namespace AzureOpenAiBenchmark;

/// <summary>
/// One cell of the test matrix: the Foundry region (resource) to call, a deployment, the
/// reasoning effort to request, and the conversation shape to run.
/// </summary>
public sealed record BenchmarkCell(string Region, string DeploymentName, string ReasoningEffort, BenchmarkScenario Scenario);
