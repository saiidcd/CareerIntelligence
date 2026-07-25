namespace CareerIntelligence.Application.Opportunities;

public interface IReevaluateOpportunityService
{
    Task<ReevaluateOpportunityResult> ReevaluateAsync(
        Guid opportunityId,
        CancellationToken cancellationToken);
}
