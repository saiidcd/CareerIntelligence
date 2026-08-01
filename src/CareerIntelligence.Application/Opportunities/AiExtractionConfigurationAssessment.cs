namespace CareerIntelligence.Application.Opportunities;

public sealed record AiExtractionConfigurationAssessment(
    AiProviderStatus Status,
    string Provider,
    string? Model,
    bool ApiKeyConfigured,
    string Message,
    bool CanAttemptProviderCall);
