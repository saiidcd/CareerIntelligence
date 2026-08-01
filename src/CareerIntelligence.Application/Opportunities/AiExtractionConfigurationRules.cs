namespace CareerIntelligence.Application.Opportunities;

public static class AiExtractionConfigurationRules
{
    public const int MinimumTimeoutSeconds = 5;
    public const int MaximumTimeoutSeconds = 120;
    private const string OpenAiProvider = "OpenAI";

    public static AiExtractionConfigurationAssessment Assess(AiExtractionOptions options, bool apiKeyConfigured)
    {
        ArgumentNullException.ThrowIfNull(options);

        var provider = string.IsNullOrWhiteSpace(options.Provider) ? OpenAiProvider : options.Provider.Trim();
        var model = string.IsNullOrWhiteSpace(options.Model) ? null : options.Model.Trim();

        if (!options.Enabled)
        {
            return new AiExtractionConfigurationAssessment(
                AiProviderStatus.Disabled,
                provider,
                model,
                apiKeyConfigured,
                "AI extraction is disabled.",
                CanAttemptProviderCall: false);
        }

        var issues = new List<string>();

        if (!string.Equals(provider, OpenAiProvider, StringComparison.OrdinalIgnoreCase))
        {
            issues.Add("The configured AI provider is not supported.");
        }

        if (string.IsNullOrWhiteSpace(model))
        {
            issues.Add("AI extraction is enabled but the model is not configured.");
        }

        if (!apiKeyConfigured)
        {
            issues.Add("AI extraction is enabled but the API key is not configured.");
        }

        if (options.TimeoutSeconds < MinimumTimeoutSeconds || options.TimeoutSeconds > MaximumTimeoutSeconds)
        {
            issues.Add($"The configured AI timeout must be between {MinimumTimeoutSeconds} and {MaximumTimeoutSeconds} seconds.");
        }

        if (!Enum.IsDefined(options.FallbackThreshold))
        {
            issues.Add("The configured AI fallback threshold is invalid.");
        }

        if (issues.Count > 0)
        {
            return new AiExtractionConfigurationAssessment(
                AiProviderStatus.Misconfigured,
                provider,
                model,
                apiKeyConfigured,
                string.Join(" ", issues),
                CanAttemptProviderCall: false);
        }

        return new AiExtractionConfigurationAssessment(
            AiProviderStatus.Configured,
            provider,
            model,
            apiKeyConfigured,
            "AI extraction is configured and ready to test.",
            CanAttemptProviderCall: true);
    }
}
