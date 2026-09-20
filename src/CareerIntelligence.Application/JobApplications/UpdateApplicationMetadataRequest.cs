using CareerIntelligence.Domain;

namespace CareerIntelligence.Application.JobApplications;

public sealed record UpdateApplicationMetadataRequest(
    DateTimeOffset? AppliedAt,
    DateTimeOffset? NextFollowUpAt,
    WaitingOn WaitingOn,
    string? CurrentContactName,
    string? CurrentContactEmail,
    string? ResumeVersion,
    string? CoverLetterVersion,
    string? ApplicationUrl,
    string? Notes);
