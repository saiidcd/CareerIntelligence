namespace CareerIntelligence.Application.Opportunities;

public sealed record SubmitOpportunityRequest(
    string CompanyName,
    string JobTitle,
    string RawPostingText,
    string? LocationText,
    string? SourceUrl);
