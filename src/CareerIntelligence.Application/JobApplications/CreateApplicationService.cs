using CareerIntelligence.Application.Abstractions;
using CareerIntelligence.Domain;

namespace CareerIntelligence.Application.JobApplications;

public sealed class CreateApplicationService(
    IJobApplicationStore applicationStore,
    IOpportunityStore opportunityStore,
    ISystemClock systemClock) : ICreateApplicationService
{
    public async Task<CreateApplicationResult> CreateAsync(CreateApplicationRequest request, CancellationToken cancellationToken)
    {
        var opportunity = await opportunityStore.GetByIdAsync(request.OpportunityId, cancellationToken);
        if (opportunity is null)
        {
            return new CreateApplicationResult(CreateApplicationOutcome.OpportunityNotFound, null);
        }

        var existing = await applicationStore.GetByOpportunityIdAsync(request.OpportunityId, cancellationToken);
        if (existing is not null)
        {
            return new CreateApplicationResult(CreateApplicationOutcome.AlreadyExists, existing.Id);
        }

        var createdAt = request.AppliedAt ?? systemClock.UtcNow;
        var application = JobApplication.Start(
            Guid.NewGuid(),
            request.OpportunityId,
            request.InitialStage,
            createdAt,
            request.AppliedAt,
            request.ApplicationUrl,
            request.Notes);

        if (request.InitialStage == ApplicationStage.Applied)
        {
            opportunity.ChangeStatus(OpportunityStatus.Applied, createdAt);
        }
        else if (opportunity.Status == OpportunityStatus.New || opportunity.Status == OpportunityStatus.Reviewing || opportunity.Status == OpportunityStatus.NotInterested)
        {
            opportunity.ChangeStatus(OpportunityStatus.Interested, createdAt);
        }

        await applicationStore.AddAsync(application, cancellationToken);
        await applicationStore.SaveChangesAsync(cancellationToken);

        return new CreateApplicationResult(CreateApplicationOutcome.Success, application.Id);
    }
}
