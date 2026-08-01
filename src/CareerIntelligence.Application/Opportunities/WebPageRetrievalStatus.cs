namespace CareerIntelligence.Application.Opportunities;

public enum WebPageRetrievalStatus
{
    Success = 0,
    InvalidUrl = 1,
    UnsupportedScheme = 2,
    BlockedDestination = 3,
    Timeout = 4,
    ResponseTooLarge = 5,
    UnsupportedContentType = 6,
    TooManyRedirects = 7,
    NotFound = 8,
    AccessDenied = 9,
    AuthenticationRequired = 10,
    ChallengePage = 11,
    EmptyContent = 12,
    NetworkFailure = 13,
    Failed = 14
}
