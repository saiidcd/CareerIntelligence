namespace CareerIntelligence.Application.Opportunities;

public sealed class ExtractJobPostingService(IJobPostingExtractor extractor) : IExtractJobPostingService
{
    public JobPostingExtractionResult Extract(string rawPostingText)
    {
        OpportunityRequestValidator.ValidateRawPostingText(rawPostingText);
        return extractor.Extract(rawPostingText);
    }
}
