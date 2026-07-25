namespace CareerIntelligence.Application.Opportunities;

public sealed record SubmitOpportunityResult(Guid OpportunityId, bool IsDuplicate);
