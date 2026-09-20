using CareerIntelligence.Application.Abstractions;

namespace CareerIntelligence.Application.JobApplications;

public sealed class ListApplicationsService(
    IJobApplicationStore applicationStore,
    ISystemClock systemClock) : IListApplicationsService
{
    public Task<IReadOnlyList<JobApplicationListItemDto>> ListAsync(ApplicationListFilter filter, CancellationToken cancellationToken)
        => applicationStore.ListAsync(filter, systemClock.UtcNow, cancellationToken);
}
