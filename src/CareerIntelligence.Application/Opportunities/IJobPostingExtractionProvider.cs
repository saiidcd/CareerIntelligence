namespace CareerIntelligence.Application.Opportunities;

public interface IJobPostingExtractionProvider
{
    string ProviderName { get; }

    Task<JobPostingExtractionOutcome> ExtractAsync(
        JobPostingExtractionRequest request,
        CancellationToken cancellationToken);
}
