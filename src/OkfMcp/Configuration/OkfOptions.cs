namespace OkfMcp.Configuration;

public sealed class OkfOptions
{
    public const string SectionName = "Okf";

    public string Root { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public string Description { get; set; } = string.Empty;

    public string? Version { get; set; }

    public string? SourceUrl { get; set; }

    public string[] Include { get; set; } = ["**/*.md"];

    public string[] Exclude { get; set; } = [];
}
