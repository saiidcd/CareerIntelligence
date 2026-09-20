using CareerIntelligence.Application.Abstractions;
using CareerIntelligence.Domain;

namespace CareerIntelligence.Application.JobApplications;

public sealed class ChangeApplicationStageService(
    IJobApplicationStore applicationStore,
    IOpportunityStore opportunityStore) : IChangeApplicationStageService
{
    public async Task<bool> ChangeAsync(Guid applicationId, ChangeApplicationStageRequest request, CancellationToken cancellationToken)
    {
        var application = await applicationStore.GetByIdAsync(applicationId, cancellationToken);
        if (application is null)
        {
            return false;
        }

        application.ChangeStage(
            request.NewStage,
            request.OccurredAt,
            request.AppliedAt,
            request.AllowReopen,
            request.Summary,
            request.Details);

        if (request.NewStage == ApplicationStage.Applied)
        {
            var opportunity = await opportunityStore.GetByIdAsync(application.OpportunityId, cancellationToken);
            opportunity?.ChangeStatus(OpportunityStatus.Applied, request.OccurredAt);
        }

        await applicationStore.SaveChangesAsync(cancellationToken);
        return true;
    }
}
