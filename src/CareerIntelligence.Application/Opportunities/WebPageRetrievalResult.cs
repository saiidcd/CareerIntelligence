namespace CareerIntelligence.Application.Opportunities;

public sealed record WebPageRetrievalResult(
    WebPageRetrievalStatus Status,
    Uri SourceUrl,
    Uri? FinalUrl,
    WebPageDocument? Document,
    string Message,
    int RedirectCount = 0,
    long? ResponseBytes = null);
