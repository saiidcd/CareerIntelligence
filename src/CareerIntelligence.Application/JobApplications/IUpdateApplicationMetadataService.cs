namespace CareerIntelligence.Application.JobApplications;

public interface IUpdateApplicationMetadataService
{
    Task<bool> UpdateAsync(Guid applicationId, UpdateApplicationMetadataRequest request, CancellationToken cancellationToken);
}
