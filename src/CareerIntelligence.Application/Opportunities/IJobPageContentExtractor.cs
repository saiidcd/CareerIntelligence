namespace CareerIntelligence.Application.Opportunities;

public interface IJobPageContentExtractor
{
    JobPageContentExtractionResult Extract(WebPageDocument document);
}
