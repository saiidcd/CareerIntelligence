namespace CareerIntelligence.Application.Opportunities;

public enum JobPostingUrlIngestionFailureCode
{
    InvalidUrl = 0,
    UnsupportedScheme = 1,
    BlockedDestination = 2,
    Timeout = 3,
    ResponseTooLarge = 4,
    UnsupportedContentType = 5,
    TooManyRedirects = 6,
    NotFound = 7,
    AccessDenied = 8,
    AuthenticationRequired = 9,
    ChallengePage = 10,
    EmptyContent = 11,
    ContentExtractionFailed = 12,
    NetworkFailure = 13,
    Failed = 14
}
