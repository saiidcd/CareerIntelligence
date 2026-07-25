using CareerIntelligence.Application.Opportunities;
using CareerIntelligence.Domain;

namespace CareerIntelligence.Web.Workflow;

public sealed class OpportunityExtractionDraftState
{
    public string RawPostingText { get; private set; } = string.Empty;
    public string? SourceUrl { get; private set; }
    public JobPostingExtractionResult? ExtractionResult { get; private set; }
    public OpportunityReviewDraft? ReviewDraft { get; private set; }

    public bool HasDraft => !string.IsNullOrWhiteSpace(RawPostingText) && ReviewDraft is not null;

    public void SetDraft(string rawPostingText, string? sourceUrl, JobPostingExtractionResult extractionResult)
    {
        RawPostingText = rawPostingText;
        SourceUrl = sourceUrl;
        ExtractionResult = extractionResult;
        ReviewDraft = new OpportunityReviewDraft
        {
            CompanyName = extractionResult.CompanyName.Value ?? string.Empty,
            JobTitle = extractionResult.Title.Value ?? string.Empty,
            LocationText = extractionResult.Location.Value,
            WorkArrangement = extractionResult.WorkArrangement.Value,
            RemotePolicyText = extractionResult.RemotePolicyText.Value,
            CompensationText = extractionResult.Compensation.CompensationText,
            MinimumBaseSalary = extractionResult.Compensation.MinimumBaseSalary,
            MaximumBaseSalary = extractionResult.Compensation.MaximumBaseSalary,
            CompensationCurrency = extractionResult.Compensation.Currency,
            ResponsibilitiesText = extractionResult.Responsibilities.Value,
            RequiredQualificationsText = extractionResult.RequiredQualifications.Value,
            PreferredQualificationsText = extractionResult.PreferredQualifications.Value
        };
    }

    public void UpdateSource(string rawPostingText, string? sourceUrl)
    {
        RawPostingText = rawPostingText;
        SourceUrl = sourceUrl;
    }

    public void Clear()
    {
        RawPostingText = string.Empty;
        SourceUrl = null;
        ExtractionResult = null;
        ReviewDraft = null;
    }
}
