using CareerIntelligence.Application.Opportunities;
using FluentAssertions;

namespace CareerIntelligence.Application.Tests;

public sealed class AiExtractionConfigurationRulesTests
{
    [Fact]
    public void Assess_returns_disabled_when_feature_is_off()
    {
        var assessment = AiExtractionConfigurationRules.Assess(new AiExtractionOptions { Enabled = false }, apiKeyConfigured: false);

        assessment.Status.Should().Be(AiProviderStatus.Disabled);
        assessment.CanAttemptProviderCall.Should().BeFalse();
        assessment.Message.Should().Be("AI extraction is disabled.");
    }

    [Fact]
    public void Assess_returns_misconfigured_when_required_values_are_missing()
    {
        var assessment = AiExtractionConfigurationRules.Assess(
            new AiExtractionOptions
            {
                Enabled = true,
                Provider = "OpenAI",
                Model = null,
                TimeoutSeconds = 4
            },
            apiKeyConfigured: false);

        assessment.Status.Should().Be(AiProviderStatus.Misconfigured);
        assessment.CanAttemptProviderCall.Should().BeFalse();
        assessment.Message.Should().Contain("model is not configured");
        assessment.Message.Should().Contain("API key is not configured");
        assessment.Message.Should().Contain("timeout must be between");
    }

    [Fact]
    public void Assess_returns_misconfigured_for_unsupported_provider()
    {
        var assessment = AiExtractionConfigurationRules.Assess(
            new AiExtractionOptions
            {
                Enabled = true,
                Provider = "CustomProvider",
                Model = "test-model",
                TimeoutSeconds = 30
            },
            apiKeyConfigured: true);

        assessment.Status.Should().Be(AiProviderStatus.Misconfigured);
        assessment.Message.Should().Contain("not supported");
    }

    [Fact]
    public void Assess_returns_configured_when_values_are_valid()
    {
        var assessment = AiExtractionConfigurationRules.Assess(
            new AiExtractionOptions
            {
                Enabled = true,
                Provider = "OpenAI",
                Model = "gpt-5-mini",
                TimeoutSeconds = 30,
                FallbackThreshold = ExtractionConfidence.Low
            },
            apiKeyConfigured: true);

        assessment.Status.Should().Be(AiProviderStatus.Configured);
        assessment.CanAttemptProviderCall.Should().BeTrue();
        assessment.Provider.Should().Be("OpenAI");
        assessment.Model.Should().Be("gpt-5-mini");
    }
}
