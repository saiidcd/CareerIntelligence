namespace CareerIntelligence.Application.Opportunities;

public sealed record AiExtractionSettingsDto(
    bool Enabled,
    string Provider,
    string? Model,
    int TimeoutSeconds,
    ExtractionConfidence FallbackThreshold,
    AiProviderStatusResult ProviderStatus,
    bool RequiresRestart);
