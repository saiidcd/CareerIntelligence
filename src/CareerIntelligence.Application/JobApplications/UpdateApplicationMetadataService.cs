using CareerIntelligence.Application.Abstractions;

namespace CareerIntelligence.Application.JobApplications;

public sealed class UpdateApplicationMetadataService(IJobApplicationStore applicationStore) : IUpdateApplicationMetadataService
{
    public async Task<bool> UpdateAsync(Guid applicationId, UpdateApplicationMetadataRequest request, CancellationToken cancellationToken)
    {
        var application = await applicationStore.GetByIdAsync(applicationId, cancellationToken);
        if (application is null)
        {
            return false;
        }

        application.UpdateMetadata(
            request.AppliedAt,
            request.NextFollowUpAt,
            request.WaitingOn,
            request.CurrentContactName,
            request.CurrentContactEmail,
            request.ResumeVersion,
            request.CoverLetterVersion,
            request.ApplicationUrl,
            request.Notes);

        await applicationStore.SaveChangesAsync(cancellationToken);
        return true;
    }
}
