namespace CareerIntelligence.Application.Opportunities;

public interface IAiProviderHealthCheck
{
    Task<AiProviderHealthResult> CheckAsync(CancellationToken cancellationToken);
}
