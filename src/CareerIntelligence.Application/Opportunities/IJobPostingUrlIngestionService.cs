namespace CareerIntelligence.Application.Opportunities;

public interface IJobPostingUrlIngestionService
{
    Task<JobPostingUrlIngestionOutcome> IngestAsync(
        JobPostingUrlIngestionRequest request,
        CancellationToken cancellationToken);
}
