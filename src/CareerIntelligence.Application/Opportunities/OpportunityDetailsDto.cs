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
    Recommendation? Recommendation,
    int? Score,
    IReadOnlyList<OpportunityFindingDto> Findings);
