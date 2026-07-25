namespace CareerIntelligence.Application.Opportunities;

public sealed record EditOpportunityRequest(
    string CompanyName,
    string JobTitle,
    string RawPostingText,
    string? LocationText,
    string? SourceUrl);
