namespace CareerIntelligence.Application.Opportunities;

public sealed record JobPageContentExtractionResult(
    bool IsSuccessful,
    string? ExtractedText,
    JobPageContentSource Source,
    string? PageTitle,
    IReadOnlyList<JobPageContentWarning> Warnings,
    JobPageContentFailureReason? FailureReason = null,
    string? FailureMessage = null);
