namespace CareerIntelligence.Application.Opportunities;

public interface IAiExtractionSettingsService
{
    Task<AiExtractionSettingsDto> GetAsync(CancellationToken cancellationToken);
}
