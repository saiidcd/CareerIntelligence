namespace CareerIntelligence.Domain;

public sealed record OpportunityDetailsInput(
    string CompanyName,
    string Title,
    string RawPostingText,
    string? LocationText,
    string? SourceUrl,
    WorkArrangement WorkArrangement,
    string? RemotePolicyText,
    string? CompensationText,
    decimal? MinimumBaseSalary,
    decimal? MaximumBaseSalary,
    string? CompensationCurrency,
    string? ResponsibilitiesText,
    string? RequiredQualificationsText,
    string? PreferredQualificationsText,
    string ContentHash);
