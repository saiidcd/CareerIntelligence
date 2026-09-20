using CareerIntelligence.Domain;

namespace CareerIntelligence.Application.JobApplications;

public sealed record ApplicationActivityDto(
    Guid Id,
    DateTimeOffset OccurredAt,
    ApplicationActivityType Type,
    string Summary,
    string? Details,
    ApplicationStage? PreviousStage,
    ApplicationStage? NewStage);
