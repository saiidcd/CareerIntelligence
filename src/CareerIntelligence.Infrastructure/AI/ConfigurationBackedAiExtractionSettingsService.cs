using CareerIntelligence.Application.Opportunities;

namespace CareerIntelligence.Infrastructure.AI;

internal sealed class ConfigurationBackedAiExtractionSettingsService(
    IAiExtractionConfiguration configuration) : IAiExtractionSettingsService
{
    public Task<AiExtractionSettingsDto> GetAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var options = configuration.GetCurrent();
        var assessment = AiExtractionConfigurationRules.Assess(options, configuration.IsApiKeyConfigured());
        var status = new AiProviderStatusResult(
            assessment.Status,
            assessment.Provider,
            assessment.Model,
            assessment.ApiKeyConfigured,
            assessment.Message);

        return Task.FromResult(new AiExtractionSettingsDto(
            options.Enabled,
            assessment.Provider,
            assessment.Model,
            options.TimeoutSeconds,
            options.FallbackThreshold,
            status,
            RequiresRestart: true));
    }
}
