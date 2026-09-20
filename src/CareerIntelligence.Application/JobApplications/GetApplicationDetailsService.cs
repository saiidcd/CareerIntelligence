using CareerIntelligence.Application.Abstractions;

namespace CareerIntelligence.Application.JobApplications;

public sealed class GetApplicationDetailsService(IJobApplicationStore applicationStore) : IGetApplicationDetailsService
{
    public Task<JobApplicationDetailsDto?> GetByIdAsync(Guid applicationId, CancellationToken cancellationToken)
        => applicationStore.GetDetailsAsync(applicationId, cancellationToken);

    public Task<JobApplicationDetailsDto?> GetByOpportunityIdAsync(Guid opportunityId, CancellationToken cancellationToken)
        => applicationStore.GetDetailsByOpportunityIdAsync(opportunityId, cancellationToken);
}
