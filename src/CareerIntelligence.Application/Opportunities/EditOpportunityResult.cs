namespace CareerIntelligence.Application.Opportunities;

public sealed record EditOpportunityResult(
    EditOpportunityOutcome Outcome,
    Guid? OpportunityId,
    Guid? EvaluationId,
    bool ReevaluationCreated);
