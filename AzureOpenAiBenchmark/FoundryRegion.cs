namespace AzureOpenAiBenchmark;

public sealed record FoundryRegion(string Name, string ResourceName)
{
    public Uri Endpoint => new($"https://{ResourceName}.services.ai.azure.com/");
}
