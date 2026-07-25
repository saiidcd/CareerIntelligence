namespace CareerIntelligence.Application.Opportunities;

public interface IJobPostingExtractor
{
    JobPostingExtractionResult Extract(string rawPostingText);
}
