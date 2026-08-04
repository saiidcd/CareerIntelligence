using CareerIntelligence.Application.Abstractions;
using CareerIntelligence.Application.Opportunities;
using CareerIntelligence.Domain;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace CareerIntelligence.Infrastructure.Persistence;

public sealed class OpportunityStore(CareerIntelligenceDbContext dbContext) : IOpportunityStore
{
    public async Task<Opportunity?> FindByContentHashAsync(string contentHash, CancellationToken cancellationToken)
        => await dbContext.Opportunities
            .Include(x => x.Evaluations)
            .FirstOrDefaultAsync(x => x.ContentHash == contentHash, cancellationToken);

    public async Task<Opportunity?> FindOtherByContentHashAsync(Guid opportunityId, string contentHash, CancellationToken cancellationToken)
        => await dbContext.Opportunities
            .FirstOrDefaultAsync(x => x.Id != opportunityId && x.ContentHash == contentHash, cancellationToken);

    public async Task<Opportunity?> GetByIdAsync(Guid id, CancellationToken cancellationToken)
        => await dbContext.Opportunities
            .Include(x => x.Evaluations)
            .ThenInclude(x => x.Findings)
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

    public Task AddAsync(Opportunity opportunity, CancellationToken cancellationToken)
        => dbContext.Opportunities.AddAsync(opportunity, cancellationToken).AsTask();

    public void TrackNewEvaluation(JobEvaluation evaluation)
    {
        dbContext.Entry(evaluation).State = EntityState.Added;
        foreach (var finding in evaluation.Findings)
        {
            dbContext.Entry(finding).State = EntityState.Added;
        }
    }

    public Task SaveChangesAsync(CancellationToken cancellationToken)
        => SaveChangesInternalAsync(cancellationToken);

    public async Task<IApplicationTransaction> BeginTransactionAsync(CancellationToken cancellationToken)
        => new EfApplicationTransaction(await dbContext.Database.BeginTransactionAsync(cancellationToken));

    public async Task<IReadOnlyList<OpportunitySummaryDto>> GetAllSummariesAsync(CancellationToken cancellationToken)
        => (await dbContext.Opportunities
            .AsNoTracking()
            .Include(x => x.Evaluations)
            .ToListAsync(cancellationToken))
            .Select(x =>
            {
                var currentEvaluation = x.Evaluations
                    .OrderByDescending(e => e.EvaluatedAt.UtcDateTime)
                    .ThenByDescending(e => e.Id)
                    .FirstOrDefault();

                return new OpportunitySummaryDto(
                    x.Id,
                    x.CompanyName,
                    x.Title,
                    currentEvaluation?.ObservedScore,
                    currentEvaluation?.PotentialScore,
                    currentEvaluation?.Recommendation,
                    currentEvaluation?.IsProvisional ?? false,
                    currentEvaluation?.CompletenessStatus,
                    x.Status,
                    x.SubmittedAt);
            })
            .OrderByDescending(x => x.SubmittedAt)
            .ToList();

    public async Task<OpportunityDetailsDto?> GetDetailsAsync(Guid id, CancellationToken cancellationToken)
    {
        var opportunity = await dbContext.Opportunities
            .AsNoTracking()
            .Include(x => x.Evaluations)
            .ThenInclude(x => x.Findings)
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

        if (opportunity is null)
        {
            return null;
        }

        var evaluations = opportunity.Evaluations
            .OrderByDescending(e => e.EvaluatedAt.UtcDateTime)
            .ThenByDescending(e => e.Id)
            .ToList();

        var currentEvaluation = evaluations.FirstOrDefault();

        return new OpportunityDetailsDto(
            opportunity.Id,
            opportunity.CompanyName,
            opportunity.Title,
            opportunity.RawPostingText,
            opportunity.LocationText,
            opportunity.SourceUrl,
            opportunity.WorkArrangement,
            opportunity.EmploymentType,
            opportunity.RemotePolicyText,
            opportunity.CompensationText,
            opportunity.MinimumBaseSalary,
            opportunity.MaximumBaseSalary,
            opportunity.CompensationCurrency,
            opportunity.ResponsibilitiesText,
            opportunity.RequiredQualificationsText,
            opportunity.PreferredQualificationsText,
            opportunity.Status,
            opportunity.SubmittedAt,
            opportunity.UpdatedAt,
            currentEvaluation is null
                ? null
                : new OpportunityEvaluationDetailsDto(
                    currentEvaluation.Id,
                    currentEvaluation.TotalScore,
                    currentEvaluation.ObservedScore,
                    currentEvaluation.PotentialScore,
                    currentEvaluation.EvidenceCompletenessPercent,
                    currentEvaluation.CompletenessStatus,
                    currentEvaluation.IsProvisional,
                    currentEvaluation.Recommendation,
                    currentEvaluation.EvaluatedAt,
                    currentEvaluation.Trigger,
                    currentEvaluation.EvaluatorVersion,
                    currentEvaluation.CareerProfileVersion,
                    currentEvaluation.Findings
                        .OrderBy(f => f.Type)
                        .ThenByDescending(f => f.ScoreImpact)
                        .Select(f => new OpportunityFindingDto(f.Type, f.Category, f.Explanation, f.ScoreImpact, f.Evidence))
                        .ToList()),
            evaluations.Count,
            evaluations
                .Select(e => new OpportunityEvaluationHistorySummaryDto(
                    e.Id,
                    e.TotalScore,
                    e.ObservedScore,
                    e.PotentialScore,
                    e.EvidenceCompletenessPercent,
                    e.CompletenessStatus,
                    e.IsProvisional,
                    e.Recommendation,
                    e.EvaluatedAt,
                    e.Trigger,
                    e.EvaluatorVersion,
                    e.CareerProfileVersion))
                .ToList());
    }

    private async Task SaveChangesInternalAsync(CancellationToken cancellationToken)
    {
        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (IsUniqueContentHashViolation(ex))
        {
            throw new DuplicateOpportunityException();
        }
    }

    private static bool IsUniqueContentHashViolation(DbUpdateException exception)
        => exception.InnerException is SqliteException sqliteException
            && sqliteException.SqliteErrorCode == 19
            && sqliteException.Message.Contains("Opportunities.ContentHash", StringComparison.OrdinalIgnoreCase);
}
