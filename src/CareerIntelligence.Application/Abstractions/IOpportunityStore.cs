using CareerIntelligence.Application.Opportunities;
using CareerIntelligence.Domain;

namespace CareerIntelligence.Application.Abstractions;

public interface IOpportunityStore
{
    Task<Opportunity?> FindByContentHashAsync(string contentHash, CancellationToken cancellationToken);
    Task<Opportunity?> FindOtherByContentHashAsync(Guid opportunityId, string contentHash, CancellationToken cancellationToken);
    Task<Opportunity?> GetByIdAsync(Guid id, CancellationToken cancellationToken);
    Task AddAsync(Opportunity opportunity, CancellationToken cancellationToken);
    void TrackNewEvaluation(JobEvaluation evaluation);
    Task SaveChangesAsync(CancellationToken cancellationToken);
    Task<IApplicationTransaction> BeginTransactionAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<OpportunitySummaryDto>> GetAllSummariesAsync(CancellationToken cancellationToken);
    Task<OpportunityDetailsDto?> GetDetailsAsync(Guid id, CancellationToken cancellationToken);
}
