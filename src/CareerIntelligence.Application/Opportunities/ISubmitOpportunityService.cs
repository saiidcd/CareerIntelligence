namespace CareerIntelligence.Application.Opportunities;

public interface ISubmitOpportunityService
{
    Task<SubmitOpportunityResult> SubmitAsync(SubmitOpportunityRequest request, CancellationToken cancellationToken);
}
