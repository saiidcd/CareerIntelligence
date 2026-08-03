namespace CareerIntelligence.Application.Opportunities;

public sealed class JobPageRetrievalOptions
{
    public const string SectionName = "JobPageRetrieval";

    public int TimeoutSeconds { get; init; } = 15;

    public int MaximumResponseBytes { get; init; } = 2_000_000;

    public int MaximumRedirects { get; init; } = 5;

    public int MinimumExtractedTextLength { get; init; } = 100;

    public string? DebugDumpDirectory { get; init; }
}
