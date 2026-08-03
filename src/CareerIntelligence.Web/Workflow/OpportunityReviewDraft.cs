using CareerIntelligence.Domain;

namespace CareerIntelligence.Web.Workflow;

public sealed class OpportunityReviewDraft
{
    public string CompanyName { get; set; } = string.Empty;
    public string JobTitle { get; set; } = string.Empty;
    public string? LocationText { get; set; }
    public WorkArrangement WorkArrangement { get; set; } = WorkArrangement.Unknown;
    public EmploymentType EmploymentType { get; set; } = EmploymentType.Unknown;
    public string? RemotePolicyText { get; set; }
    public string? CompensationText { get; set; }
    public decimal? MinimumBaseSalary { get; set; }
    public decimal? MaximumBaseSalary { get; set; }
    public string? CompensationCurrency { get; set; }
    public string? ResponsibilitiesText { get; set; }
    public string? RequiredQualificationsText { get; set; }
    public string? PreferredQualificationsText { get; set; }
}
