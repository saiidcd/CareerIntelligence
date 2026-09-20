namespace CareerIntelligence.Application.JobApplications;

public interface IChangeApplicationStageService
{
    Task<bool> ChangeAsync(Guid applicationId, ChangeApplicationStageRequest request, CancellationToken cancellationToken);
}
