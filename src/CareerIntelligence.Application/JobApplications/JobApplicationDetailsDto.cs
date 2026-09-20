using CareerIntelligence.Domain;

namespace CareerIntelligence.Application.JobApplications;

public sealed record JobApplicationDetailsDto(
    Guid Id,
    Guid OpportunityId,
    string CompanyName,
    string RoleTitle,
    int? ObservedScore,
    Recommendation? Recommendation,
    ApplicationStage CurrentStage,
    DateTimeOffset? AppliedAt,
    DateTimeOffset LastActivityAt,
    DateTimeOffset? NextFollowUpAt,
    WaitingOn WaitingOn,
    string? CurrentContactName,
    string? CurrentContactEmail,
    string? ResumeVersion,
    string? CoverLetterVersion,
    string? ApplicationUrl,
    string? Notes,
    IReadOnlyList<ApplicationActivityDto> Activities);
