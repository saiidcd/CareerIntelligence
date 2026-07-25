using CareerIntelligence.Application.Abstractions;
using CareerIntelligence.Domain;

namespace CareerIntelligence.Application.Opportunities;

public sealed class ChangeOpportunityStatusService(IOpportunityStore opportunityStore) : IChangeOpportunityStatusService
{
    public async Task ChangeAsync(Guid opportunityId, OpportunityStatus status, CancellationToken cancellationToken)
    {
        var opportunity = await opportunityStore.GetByIdAsync(opportunityId, cancellationToken);
        if (opportunity is null)
        {
            throw new ApplicationValidationException("The opportunity could not be found.");
        }

        opportunity.ChangeStatus(status, DateTimeOffset.UtcNow);
        await opportunityStore.SaveChangesAsync(cancellationToken);
    }
}
