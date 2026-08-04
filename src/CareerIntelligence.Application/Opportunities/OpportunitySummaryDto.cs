using CareerIntelligence.Domain;

namespace CareerIntelligence.Application.Opportunities;

public sealed record OpportunitySummaryDto(
    Guid Id,
    string CompanyName,
    string Title,
    int? Score,
    int? PotentialScore,
    Recommendation? Recommendation,
    bool IsProvisional,
    EvaluationCompletenessStatus? CompletenessStatus,
    OpportunityStatus Status,
    DateTimeOffset SubmittedAt);
