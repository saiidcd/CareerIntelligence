namespace CareerIntelligence.Application.Opportunities;

public sealed record ReevaluateOpportunityResult(
    ReevaluateOpportunityOutcome Outcome,
    Guid? OpportunityId,
    Guid? EvaluationId);
