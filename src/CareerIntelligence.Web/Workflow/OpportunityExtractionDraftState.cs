using CareerIntelligence.Application.Opportunities;
using CareerIntelligence.Domain;

namespace CareerIntelligence.Web.Workflow;

public sealed class OpportunityExtractionDraftState
{
    public string RawPostingText { get; private set; } = string.Empty;
    public string? SourceUrl { get; private set; }
    public OpportunityIngestionSummary IngestionSummary { get; private set; } = new();
    public JobPostingExtractionOutcome? ExtractionOutcome { get; private set; }
    public JobPostingExtractionResult? ExtractionResult => ExtractionOutcome?.Result;
    public OpportunityReviewDraft? ReviewDraft { get; private set; }

    public bool HasDraft => !string.IsNullOrWhiteSpace(RawPostingText) && ReviewDraft is not null;

    public void SetDraft(string rawPostingText, string? sourceUrl, JobPostingExtractionOutcome extractionOutcome)
        => SetDraft(
            rawPostingText,
            sourceUrl,
            extractionOutcome,
            new OpportunityIngestionSummary
            {
                Method = OpportunityIngestionMethod.PastePosting,
                SubmittedUrl = sourceUrl,
                FinalUrl = sourceUrl
            });

    public void SetDraft(
        string rawPostingText,
        string? sourceUrl,
        JobPostingExtractionOutcome extractionOutcome,
        OpportunityIngestionSummary ingestionSummary)
    {
        RawPostingText = rawPostingText;
        SourceUrl = sourceUrl;
        IngestionSummary = ingestionSummary;
        ExtractionOutcome = extractionOutcome;
        var extractionResult = extractionOutcome.Result;
        ReviewDraft = new OpportunityReviewDraft
        {
            CompanyName = extractionResult.CompanyName.Value ?? string.Empty,
            JobTitle = extractionResult.Title.Value ?? string.Empty,
            LocationText = extractionResult.Location.Value,
            WorkArrangement = extractionResult.WorkArrangement.Value,
            EmploymentType = extractionResult.EmploymentType.Value,
            RemotePolicyText = extractionResult.RemotePolicyText.Value,
            CompensationText = extractionResult.Compensation.CompensationTextValue,
            MinimumBaseSalary = extractionResult.Compensation.MinimumBaseSalaryValue,
            MaximumBaseSalary = extractionResult.Compensation.MaximumBaseSalaryValue,
            CompensationCurrency = extractionResult.Compensation.CurrencyValue,
            ResponsibilitiesText = extractionResult.Responsibilities.Value,
            RequiredQualificationsText = extractionResult.RequiredQualifications.Value,
            PreferredQualificationsText = extractionResult.PreferredQualifications.Value
        };
    }

    public void UpdateSource(string rawPostingText, string? sourceUrl)
    {
        RawPostingText = rawPostingText;
        SourceUrl = sourceUrl;
        IngestionSummary = new OpportunityIngestionSummary
        {
            Method = OpportunityIngestionMethod.PastePosting,
            SubmittedUrl = sourceUrl,
            FinalUrl = sourceUrl
        };
    }

    public void Clear()
    {
        RawPostingText = string.Empty;
        SourceUrl = null;
        IngestionSummary = new OpportunityIngestionSummary();
        ExtractionOutcome = null;
        ReviewDraft = null;
    }
}
