namespace CareerIntelligence.Application.Opportunities;

public sealed class AiExtractionOptions
{
    public const string SectionName = "AI:Extraction";

    public bool Enabled { get; set; }
    public string Provider { get; set; } = "OpenAI";
    public string Model { get; set; } = string.Empty;
    public ExtractionConfidence MinimumFallbackConfidence { get; set; } = ExtractionConfidence.Medium;
    public TimeSpan RequestTimeout { get; set; } = TimeSpan.FromSeconds(20);
}
