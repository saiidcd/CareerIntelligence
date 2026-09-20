using CareerIntelligence.Application.JobApplications;
using CareerIntelligence.Domain;

namespace CareerIntelligence.Application.Abstractions;

public interface IJobApplicationStore
{
    Task<JobApplication?> GetByIdAsync(Guid id, CancellationToken cancellationToken);
    Task<JobApplication?> GetByOpportunityIdAsync(Guid opportunityId, CancellationToken cancellationToken);
    Task AddAsync(JobApplication application, CancellationToken cancellationToken);
    Task SaveChangesAsync(CancellationToken cancellationToken);
    Task<JobApplicationDetailsDto?> GetDetailsAsync(Guid id, CancellationToken cancellationToken);
    Task<JobApplicationDetailsDto?> GetDetailsByOpportunityIdAsync(Guid opportunityId, CancellationToken cancellationToken);
    Task<IReadOnlyList<JobApplicationListItemDto>> ListAsync(ApplicationListFilter filter, DateTimeOffset now, CancellationToken cancellationToken);
}
