using CareerIntelligence.Application.Opportunities;

namespace CareerIntelligence.Infrastructure.AI;

internal sealed class ConfigurationBackedAiExtractionConfiguration(
    AiExtractionOptions options,
    string? apiKey) : IAiExtractionConfiguration
{
    private readonly AiExtractionOptions _options = options;
    private readonly string? _apiKey = apiKey;

    public AiExtractionOptions GetCurrent() => _options;

    public bool IsApiKeyConfigured() => !string.IsNullOrWhiteSpace(_apiKey ?? _options.ApiKey);
}
