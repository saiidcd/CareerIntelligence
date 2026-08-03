namespace CareerIntelligence.Application.Opportunities;

public sealed record JobPageContentExtractionResult(
    bool IsSuccessful,
    string? ExtractedText,
    JobPageContentSource Source,
    string? PageTitle,
    IReadOnlyList<JobPageContentWarning> Warnings,
    JobPageMetadataHints? MetadataHints = null,
    JobPageContentFailureReason? FailureReason = null,
    string? FailureMessage = null);
