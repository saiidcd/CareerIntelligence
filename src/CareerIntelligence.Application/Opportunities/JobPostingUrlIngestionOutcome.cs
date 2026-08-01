namespace CareerIntelligence.Application.Opportunities;

public sealed record JobPostingUrlIngestionOutcome(
    bool IsSuccessful,
    Uri SourceUrl,
    Uri? FinalUrl,
    string? ExtractedPostingText,
    JobPostingExtractionOutcome? ExtractionOutcome,
    JobPageContentSource ContentSource,
    IReadOnlyList<JobPostingUrlIngestionWarning> Warnings,
    JobPostingUrlIngestionFailure? Failure);
