namespace CareerIntelligence.Application.Opportunities;

public interface IOpportunityQueryService
{
    Task<IReadOnlyList<OpportunitySummaryDto>> GetAllAsync(CancellationToken cancellationToken);
    Task<OpportunityDetailsDto?> GetByIdAsync(Guid id, CancellationToken cancellationToken);
}
