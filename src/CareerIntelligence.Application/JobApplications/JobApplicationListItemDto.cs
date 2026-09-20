using CareerIntelligence.Domain;

namespace CareerIntelligence.Application.JobApplications;

public sealed record JobApplicationListItemDto(
    Guid Id,
    Guid OpportunityId,
    string CompanyName,
    string RoleTitle,
    ApplicationStage CurrentStage,
    DateTimeOffset? AppliedAt,
    DateTimeOffset LastActivityAt,
    DateTimeOffset? NextFollowUpAt,
    WaitingOn WaitingOn,
    int? ObservedScore,
    Recommendation? Recommendation,
    bool IsFollowUpOverdue);
