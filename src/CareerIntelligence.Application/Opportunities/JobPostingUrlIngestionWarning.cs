namespace CareerIntelligence.Application.Opportunities;

public sealed record JobPostingUrlIngestionWarning(
    JobPostingUrlIngestionWarningCode Code,
    string Message);
