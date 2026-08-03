namespace CareerIntelligence.Domain;

public sealed record OpportunityDetailsInput(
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
    string ContentHash)
{
    public OpportunityDetailsInput(
        string companyName,
        string title,
        string rawPostingText,
        string? locationText,
        string? sourceUrl,
        WorkArrangement workArrangement,
        string? remotePolicyText,
        string? compensationText,
        decimal? minimumBaseSalary,
        decimal? maximumBaseSalary,
        string? compensationCurrency,
        string? responsibilitiesText,
        string? requiredQualificationsText,
        string? preferredQualificationsText,
        string contentHash)
        : this(
            companyName,
            title,
            rawPostingText,
            locationText,
            sourceUrl,
            workArrangement,
            EmploymentType.Unknown,
            remotePolicyText,
            compensationText,
            minimumBaseSalary,
            maximumBaseSalary,
            compensationCurrency,
            responsibilitiesText,
            requiredQualificationsText,
            preferredQualificationsText,
            contentHash)
    {
    }
}
