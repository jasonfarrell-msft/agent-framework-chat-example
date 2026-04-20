namespace ChatApi.Options;

public sealed class CosmosOptions
{
    public const string SectionName = "Cosmos";

    public string Endpoint { get; set; } = string.Empty;
    public string Database { get; set; } = "chat";
    public string Container { get; set; } = "threads";
}
