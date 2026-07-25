using CareerIntelligence.Domain;

namespace CareerIntelligence.Application.Opportunities;

public interface IChangeOpportunityStatusService
{
    Task ChangeAsync(Guid opportunityId, OpportunityStatus status, CancellationToken cancellationToken);
}
