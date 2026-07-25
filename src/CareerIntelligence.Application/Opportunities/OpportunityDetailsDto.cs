using CareerIntelligence.Domain;

namespace CareerIntelligence.Application.Opportunities;

public sealed record OpportunityDetailsDto(
    Guid Id,
    string CompanyName,
    string Title,
    string RawPostingText,
    string? LocationText,
    string? SourceUrl,
    OpportunityStatus Status,
    DateTimeOffset SubmittedAt,
    DateTimeOffset? UpdatedAt,
    OpportunityEvaluationDetailsDto? CurrentEvaluation,
    int EvaluationCount,
    IReadOnlyList<OpportunityEvaluationHistorySummaryDto> EvaluationHistory);
