namespace CareerIntelligence.Application.JobApplications;

public interface IGetApplicationDetailsService
{
    Task<JobApplicationDetailsDto?> GetByIdAsync(Guid applicationId, CancellationToken cancellationToken);
    Task<JobApplicationDetailsDto?> GetByOpportunityIdAsync(Guid opportunityId, CancellationToken cancellationToken);
}
