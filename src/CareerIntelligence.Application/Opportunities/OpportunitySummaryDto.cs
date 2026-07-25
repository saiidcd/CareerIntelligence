using CareerIntelligence.Domain;

namespace CareerIntelligence.Application.Opportunities;

public sealed record OpportunitySummaryDto(
    Guid Id,
    string CompanyName,
    string Title,
    int? Score,
    Recommendation? Recommendation,
    OpportunityStatus Status,
    DateTimeOffset SubmittedAt);
