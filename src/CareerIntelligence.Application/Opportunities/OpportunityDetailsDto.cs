using CareerIntelligence.Domain;

namespace CareerIntelligence.Application.Opportunities;

public sealed record OpportunityDetailsDto(
    Guid Id,
    string CompanyName,
    string Title,
    string RawPostingText,
    string? LocationText,
    string? SourceUrl,
    WorkArrangement WorkArrangement,
    EmploymentType EmploymentType,
    string? RemotePolicyText,
    string? CompensationText,
    decimal? MinimumBaseSalary,
    decimal? MaximumBaseSalary,
    string? CompensationCurrency,
    string? ResponsibilitiesText,
    string? RequiredQualificationsText,
    string? PreferredQualificationsText,
    OpportunityStatus Status,
    DateTimeOffset SubmittedAt,
    DateTimeOffset? UpdatedAt,
    OpportunityEvaluationDetailsDto? CurrentEvaluation,
    int EvaluationCount,
    IReadOnlyList<OpportunityEvaluationHistorySummaryDto> EvaluationHistory);
