namespace CareerIntelligence.Application.Opportunities;

public interface IExtractJobPostingService
{
    Task<JobPostingExtractionOutcome> ExtractAsync(string rawPostingText, CancellationToken cancellationToken);
}
