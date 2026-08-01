namespace CareerIntelligence.Application.Opportunities;

public interface IWebPageRetriever
{
    Task<WebPageRetrievalResult> RetrieveAsync(
        Uri sourceUrl,
        CancellationToken cancellationToken);
}
