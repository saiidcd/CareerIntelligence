using CareerIntelligence.Domain;

namespace CareerIntelligence.Application.Opportunities;

public sealed record OpportunityFindingDto(
    FindingType Type,
    string Category,
    string Explanation,
    int ScoreImpact,
    string? Evidence);
