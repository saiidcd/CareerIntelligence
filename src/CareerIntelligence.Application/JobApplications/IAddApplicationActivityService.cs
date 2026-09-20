namespace CareerIntelligence.Application.JobApplications;

public interface IAddApplicationActivityService
{
    Task<bool> AddAsync(Guid applicationId, AddApplicationActivityRequest request, CancellationToken cancellationToken);
}
