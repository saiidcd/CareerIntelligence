namespace CareerIntelligence.Application.Opportunities;

public sealed record AiProviderHealthResult(
    AiProviderStatus Status,
    string Provider,
    string? Model,
    TimeSpan? Duration,
    string Message);
