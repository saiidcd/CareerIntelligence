using CareerIntelligence.Domain;

namespace CareerIntelligence.Application.JobApplications;

public sealed record CreateApplicationRequest(
    Guid OpportunityId,
    ApplicationStage InitialStage,
    DateTimeOffset? AppliedAt = null,
    string? ApplicationUrl = null,
    string? Notes = null);
