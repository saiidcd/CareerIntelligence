namespace CareerIntelligence.Application.JobApplications;

public interface ICreateApplicationService
{
    Task<CreateApplicationResult> CreateAsync(CreateApplicationRequest request, CancellationToken cancellationToken);
}
