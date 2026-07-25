using CareerIntelligence.Application.Abstractions;

namespace CareerIntelligence.Application.Opportunities;

public sealed class OpportunityQueryService(IOpportunityStore opportunityStore) : IOpportunityQueryService
{
    public Task<IReadOnlyList<OpportunitySummaryDto>> GetAllAsync(CancellationToken cancellationToken)
        => opportunityStore.GetAllSummariesAsync(cancellationToken);

    public Task<OpportunityDetailsDto?> GetByIdAsync(Guid id, CancellationToken cancellationToken)
        => opportunityStore.GetDetailsAsync(id, cancellationToken);
}
