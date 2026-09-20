using CareerIntelligence.Application.Abstractions;

namespace CareerIntelligence.Application.JobApplications;

public sealed class AddApplicationActivityService(IJobApplicationStore applicationStore) : IAddApplicationActivityService
{
    public async Task<bool> AddAsync(Guid applicationId, AddApplicationActivityRequest request, CancellationToken cancellationToken)
    {
        var application = await applicationStore.GetByIdAsync(applicationId, cancellationToken);
        if (application is null)
        {
            return false;
        }

        application.AddActivity(Guid.NewGuid(), request.OccurredAt, request.Type, request.Summary, request.Details);
        await applicationStore.SaveChangesAsync(cancellationToken);
        return true;
    }
}
