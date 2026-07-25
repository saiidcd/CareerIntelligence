using CareerIntelligence.Application.Abstractions;
using CareerIntelligence.Application.Opportunities;
using CareerIntelligence.Domain;
using Microsoft.EntityFrameworkCore;

namespace CareerIntelligence.Infrastructure.Persistence;

public sealed class OpportunityStore(CareerIntelligenceDbContext dbContext) : IOpportunityStore
{
    public async Task<Opportunity?> FindByContentHashAsync(string contentHash, CancellationToken cancellationToken)
        => await dbContext.Opportunities.Include(x => x.JobEvaluation).FirstOrDefaultAsync(x => x.ContentHash == contentHash, cancellationToken);

    public async Task<Opportunity?> GetByIdAsync(Guid id, CancellationToken cancellationToken)
        => await dbContext.Opportunities.Include(x => x.JobEvaluation).ThenInclude(x => x!.Findings).FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

    public Task AddAsync(Opportunity opportunity, CancellationToken cancellationToken)
        => dbContext.Opportunities.AddAsync(opportunity, cancellationToken).AsTask();

    public Task SaveChangesAsync(CancellationToken cancellationToken)
        => dbContext.SaveChangesAsync(cancellationToken);

    public async Task<IApplicationTransaction> BeginTransactionAsync(CancellationToken cancellationToken)
        => new EfApplicationTransaction(await dbContext.Database.BeginTransactionAsync(cancellationToken));

    public async Task<IReadOnlyList<OpportunitySummaryDto>> GetAllSummariesAsync(CancellationToken cancellationToken)
        => (await dbContext.Opportunities
            .AsNoTracking()
            .Select(x => new OpportunitySummaryDto(
                x.Id,
                x.CompanyName,
                x.Title,
                x.JobEvaluation != null ? x.JobEvaluation.TotalScore : null,
                x.JobEvaluation != null ? x.JobEvaluation.Recommendation : null,
                x.Status,
                x.SubmittedAt))
            .ToListAsync(cancellationToken))
            .OrderByDescending(x => x.SubmittedAt)
            .ToList();

    public async Task<OpportunityDetailsDto?> GetDetailsAsync(Guid id, CancellationToken cancellationToken)
        => await dbContext.Opportunities
            .AsNoTracking()
            .Where(x => x.Id == id)
            .Select(x => new OpportunityDetailsDto(
                x.Id,
                x.CompanyName,
                x.Title,
                x.RawPostingText,
                x.LocationText,
                x.SourceUrl,
                x.Status,
                x.SubmittedAt,
                x.JobEvaluation != null ? x.JobEvaluation.Recommendation : null,
                x.JobEvaluation != null ? x.JobEvaluation.TotalScore : null,
                x.JobEvaluation != null
                    ? x.JobEvaluation.Findings
                        .OrderBy(f => f.Type)
                        .ThenByDescending(f => f.ScoreImpact)
                        .Select(f => new OpportunityFindingDto(f.Type, f.Category, f.Explanation, f.ScoreImpact, f.Evidence))
                        .ToList()
                    : new List<OpportunityFindingDto>()))
            .FirstOrDefaultAsync(cancellationToken);
}
