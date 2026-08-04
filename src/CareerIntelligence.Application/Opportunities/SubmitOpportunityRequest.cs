using CareerIntelligence.Domain;

namespace CareerIntelligence.Application.Opportunities;

public sealed record SubmitOpportunityRequest(
    string CompanyName,
    string JobTitle,
    string RawPostingText,
    string? LocationText,
    string? SourceUrl,
    WorkArrangement WorkArrangement = WorkArrangement.Unknown,
    EmploymentType EmploymentType = EmploymentType.Unknown,
    string? RemotePolicyText = null,
    string? CompensationText = null,
    decimal? MinimumBaseSalary = null,
    decimal? MaximumBaseSalary = null,
    string? CompensationCurrency = null,
    string? ResponsibilitiesText = null,
    string? RequiredQualificationsText = null,
    string? PreferredQualificationsText = null);
