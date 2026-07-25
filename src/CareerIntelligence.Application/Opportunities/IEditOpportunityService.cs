namespace CareerIntelligence.Application.Opportunities;

public interface IEditOpportunityService
{
    Task<EditOpportunityResult> EditAsync(
        Guid opportunityId,
        EditOpportunityRequest request,
        CancellationToken cancellationToken);
}
