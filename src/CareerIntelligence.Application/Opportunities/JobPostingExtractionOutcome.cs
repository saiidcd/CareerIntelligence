namespace CareerIntelligence.Application.Opportunities;

public sealed record JobPostingExtractionOutcome(
    JobPostingExtractionResult Result,
    bool AiFallbackAttempted,
    bool AiFallbackSucceeded,
    IReadOnlyList<JobPostingExtractionWarning> Warnings);
