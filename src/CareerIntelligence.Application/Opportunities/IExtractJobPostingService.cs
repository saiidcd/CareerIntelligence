namespace CareerIntelligence.Application.Opportunities;

public interface IExtractJobPostingService
{
    JobPostingExtractionResult Extract(string rawPostingText);
}
