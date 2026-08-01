using CareerIntelligence.Application.Opportunities;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OpenAI.Chat;

namespace CareerIntelligence.Infrastructure.AI;

public static class AddCareerIntelligenceAiExtensions
{
    public static IServiceCollection AddCareerIntelligenceAi(this IServiceCollection services, IConfiguration configuration)
    {
        var options = BindOptions(configuration.GetSection(AiExtractionOptions.SectionName));
        var apiKey = ResolveApiKey(configuration);

        services.AddSingleton<IAiExtractionConfiguration>(
            new ConfigurationBackedAiExtractionConfiguration(options, apiKey));

        services.AddScoped<IAiExtractionSettingsService, ConfigurationBackedAiExtractionSettingsService>();
        services.AddScoped<IAiProviderHealthCheck, OpenAiProviderHealthCheck>();
        services.AddSingleton<IDeterministicJobPostingExtractionProvider, DeterministicJobPostingExtractor>();
        services.AddScoped<IJobPostingExtractionProvider, CompositeJobPostingExtractionProvider>();
        services.AddScoped<LlmJobPostingExtractionPromptFactory>();

        var assessment = AiExtractionConfigurationRules.Assess(options, !string.IsNullOrWhiteSpace(apiKey));

        if (assessment.CanAttemptProviderCall
            && string.Equals(assessment.Provider, "OpenAI", StringComparison.OrdinalIgnoreCase)
            && !string.IsNullOrWhiteSpace(assessment.Model))
        {
            services.AddSingleton<IChatClient>(_ =>
                new ChatClient(assessment.Model, apiKey!).AsIChatClient());
            services.AddScoped<IAiJobPostingExtractionProvider, LlmJobPostingExtractionProvider>();
        }

        return services;
    }

    private static string? ResolveApiKey(IConfiguration configuration)
        => configuration[$"{AiExtractionOptions.SectionName}:ApiKey"]
            ?? configuration["OpenAI:ApiKey"];

    private static AiExtractionOptions BindOptions(IConfiguration configuration)
    {
        var options = new AiExtractionOptions();

        if (bool.TryParse(configuration["Enabled"], out var enabled))
        {
            options.Enabled = enabled;
        }

        if (!string.IsNullOrWhiteSpace(configuration["Provider"]))
        {
            options.Provider = configuration["Provider"]!;
        }

        if (configuration["Model"] is { Length: > 0 } model)
        {
            options.Model = model;
        }

        if (int.TryParse(configuration["TimeoutSeconds"], out var timeoutSeconds))
        {
            options.TimeoutSeconds = timeoutSeconds;
        }

        if (Enum.TryParse<ExtractionConfidence>(configuration["FallbackThreshold"], ignoreCase: true, out var fallbackThreshold))
        {
            options.FallbackThreshold = fallbackThreshold;
        }

        if (configuration["ApiKey"] is { Length: > 0 } apiKey)
        {
            options.ApiKey = apiKey;
        }

        return options;
    }
}
