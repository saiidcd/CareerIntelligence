using Microsoft.Extensions.Logging;

namespace CareerIntelligence.Application.Opportunities;

public sealed class CompositeJobPostingExtractionProvider(
    IDeterministicJobPostingExtractionProvider deterministicProvider,
    IEnumerable<IAiJobPostingExtractionProvider> aiProviders,
    IAiExtractionConfiguration configuration,
    ILogger<CompositeJobPostingExtractionProvider> logger) : IJobPostingExtractionProvider
{
    public string ProviderName => "Composite";

    public async Task<JobPostingExtractionOutcome> ExtractAsync(
        JobPostingExtractionRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var options = configuration.GetCurrent();
        var deterministicOutcome = await deterministicProvider.ExtractAsync(request, cancellationToken);
        var deterministicResult = deterministicOutcome.Result;
        var fallbackCandidates = deterministicResult.GetFallbackCandidates(options.FallbackThreshold);

        if (fallbackCandidates.Count == 0)
        {
            return deterministicOutcome;
        }

        if (!options.Enabled)
        {
            return deterministicOutcome;
        }

        var aiProvider = ResolveAiProvider(aiProviders, options.Provider);
        if (aiProvider is null)
        {
            logger.LogWarning(
                "AI extraction enabled but no provider was registered. Requested fallback fields: {RequestedFields}.",
                fallbackCandidates);

            return deterministicOutcome with
            {
                Warnings = [JobPostingExtractionResultExtensions.CreateAiNotConfiguredWarning()]
            };
        }

        logger.LogInformation(
            "Attempting AI extraction fallback via provider {ProviderName} for {FieldCount} field(s): {RequestedFields}.",
            aiProvider.ProviderName,
            fallbackCandidates.Count,
            fallbackCandidates);

        var aiAttempt = await aiProvider.ExtractWeakFieldsAsync(
            new JobPostingExtractionRequest(request.RawPostingText, fallbackCandidates),
            cancellationToken);

        if (!aiAttempt.Succeeded)
        {
            return deterministicOutcome with
            {
                AiFallbackAttempted = true,
                Warnings = aiAttempt.Warning is null ? [] : [aiAttempt.Warning]
            };
        }

        var merged = deterministicResult.MergeWithAiFallback(aiAttempt.Result);
        return new JobPostingExtractionOutcome(
            merged,
            AiFallbackAttempted: true,
            AiFallbackSucceeded: true,
            Warnings: []);
    }

    private static IAiJobPostingExtractionProvider? ResolveAiProvider(
        IEnumerable<IAiJobPostingExtractionProvider> providers,
        string configuredProvider)
    {
        var providerList = providers.ToList();
        if (providerList.Count == 0)
        {
            return null;
        }

        return providerList.FirstOrDefault(x => x.ProviderName.Equals(configuredProvider, StringComparison.OrdinalIgnoreCase))
            ?? providerList.FirstOrDefault();
    }
}
