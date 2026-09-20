using CareerIntelligence.Domain;

namespace CareerIntelligence.Application.JobApplications;

public sealed record AddApplicationActivityRequest(
    DateTimeOffset OccurredAt,
    ApplicationActivityType Type,
    string Summary,
    string? Details = null);
