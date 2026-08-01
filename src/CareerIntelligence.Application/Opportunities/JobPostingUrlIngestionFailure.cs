namespace CareerIntelligence.Application.Opportunities;

public sealed record JobPostingUrlIngestionFailure(
    JobPostingUrlIngestionFailureCode Code,
    string Message);
