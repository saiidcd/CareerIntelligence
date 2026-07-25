using CareerIntelligence.Domain;

namespace CareerIntelligence.Application.Opportunities;

public sealed record OpportunityEvaluationDetailsDto(
    Guid EvaluationId,
    int TotalScore,
    Recommendation Recommendation,
    DateTimeOffset EvaluatedAt,
    EvaluationTrigger Trigger,
    string EvaluatorVersion,
    int CareerProfileVersion,
    IReadOnlyList<OpportunityFindingDto> Findings);
