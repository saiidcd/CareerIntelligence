namespace CareerIntelligence.Application.Opportunities;

public sealed class AiExtractionOptions
{
    public const string SectionName = "AI:Extraction";

    public bool Enabled { get; set; }
    public string Provider { get; set; } = "OpenAI";
    public string? Model { get; set; }
    public int TimeoutSeconds { get; set; } = 30;
    public ExtractionConfidence FallbackThreshold { get; set; } = ExtractionConfidence.Low;
    public string? ApiKey { get; set; }

    public TimeSpan GetTimeout() => TimeSpan.FromSeconds(TimeoutSeconds);
}
