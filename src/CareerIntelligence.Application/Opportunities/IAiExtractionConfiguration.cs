namespace CareerIntelligence.Application.Opportunities;

public interface IAiExtractionConfiguration
{
    AiExtractionOptions GetCurrent();
    bool IsApiKeyConfigured();
}
