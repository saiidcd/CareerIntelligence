using CareerIntelligence.Domain;

namespace CareerIntelligence.Application.JobApplications;

public sealed record ChangeApplicationStageRequest(
    ApplicationStage NewStage,
    DateTimeOffset OccurredAt,
    DateTimeOffset? AppliedAt = null,
    bool AllowReopen = false,
    string? Summary = null,
    string? Details = null);
