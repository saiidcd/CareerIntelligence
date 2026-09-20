namespace CareerIntelligence.Application.JobApplications;

public interface IListApplicationsService
{
    Task<IReadOnlyList<JobApplicationListItemDto>> ListAsync(ApplicationListFilter filter, CancellationToken cancellationToken);
}
