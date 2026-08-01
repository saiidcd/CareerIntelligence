namespace CareerIntelligence.Application.Opportunities;

public interface IAiJobPostingExtractionProvider
{
    string ProviderName { get; }

    Task<AiJobPostingExtractionAttemptResult> ExtractWeakFieldsAsync(
        JobPostingExtractionRequest request,
        CancellationToken cancellationToken);
}
