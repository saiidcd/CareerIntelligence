namespace CareerIntelligence.Application.Opportunities;

public enum JobPageContentFailureReason
{
    EmptyContent = 0,
    ChallengePage = 1,
    AuthenticationRequired = 2,
    AccessDenied = 3,
    IncompleteContent = 4,
    Failed = 5
}
