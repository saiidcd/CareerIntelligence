namespace CareerIntelligence.Application.Opportunities;

public sealed record JobPostingExtractionWarning(
    JobPostingExtractionWarningCode Code,
    string Message);
