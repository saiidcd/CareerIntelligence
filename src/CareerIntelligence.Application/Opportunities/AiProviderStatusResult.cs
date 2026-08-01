namespace CareerIntelligence.Application.Opportunities;

public sealed record AiProviderStatusResult(
    AiProviderStatus Status,
    string Provider,
    string? Model,
    bool ApiKeyConfigured,
    string Message);
