namespace ChatApi.Options;

public sealed class FoundryOptions
{
    public const string SectionName = "Foundry";

    public string ProjectEndpoint { get; set; } = string.Empty;
    public string ModelDeployment { get; set; } = "gpt-5.2";
}
