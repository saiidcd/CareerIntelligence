namespace CareerIntelligence.Application.JobApplications;

public sealed record CreateApplicationResult(CreateApplicationOutcome Outcome, Guid? ApplicationId);
