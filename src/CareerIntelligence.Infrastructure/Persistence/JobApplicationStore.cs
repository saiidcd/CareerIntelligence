using CareerIntelligence.Application.Abstractions;
using CareerIntelligence.Application.JobApplications;
using CareerIntelligence.Domain;
using Microsoft.EntityFrameworkCore;

namespace CareerIntelligence.Infrastructure.Persistence;

public sealed class JobApplicationStore(CareerIntelligenceDbContext dbContext) : IJobApplicationStore
{
    public async Task<JobApplication?> GetByIdAsync(Guid id, CancellationToken cancellationToken)
        => await dbContext.JobApplications
            .Include(x => x.Activities)
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

    public async Task<JobApplication?> GetByOpportunityIdAsync(Guid opportunityId, CancellationToken cancellationToken)
        => await dbContext.JobApplications
            .Include(x => x.Activities)
            .FirstOrDefaultAsync(x => x.OpportunityId == opportunityId, cancellationToken);

    public Task AddAsync(JobApplication application, CancellationToken cancellationToken)
        => dbContext.JobApplications.AddAsync(application, cancellationToken).AsTask();

    public Task SaveChangesAsync(CancellationToken cancellationToken)
        => dbContext.SaveChangesAsync(cancellationToken);

    public Task<JobApplicationDetailsDto?> GetDetailsAsync(Guid id, CancellationToken cancellationToken)
        => GetDetailsInternalAsync(query => query.FirstOrDefaultAsync(x => x.Id == id, cancellationToken), cancellationToken);

    public Task<JobApplicationDetailsDto?> GetDetailsByOpportunityIdAsync(Guid opportunityId, CancellationToken cancellationToken)
        => GetDetailsInternalAsync(query => query.FirstOrDefaultAsync(x => x.OpportunityId == opportunityId, cancellationToken), cancellationToken);

    public async Task<IReadOnlyList<JobApplicationListItemDto>> ListAsync(ApplicationListFilter filter, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var items = await dbContext.JobApplications
            .AsNoTracking()
            .Include(x => x.Activities)
            .Join(
                dbContext.Opportunities.AsNoTracking().Include(x => x.Evaluations),
                application => application.OpportunityId,
                opportunity => opportunity.Id,
                (application, opportunity) => new { application, opportunity })
            .ToListAsync(cancellationToken);

        return items
            .Select(x =>
            {
                var currentEvaluation = x.opportunity.Evaluations
                    .OrderByDescending(e => e.EvaluatedAt.UtcDateTime)
                    .ThenByDescending(e => e.Id)
                    .FirstOrDefault();
                var isOverdue = x.application.NextFollowUpAt is { } nextFollowUpAt && nextFollowUpAt < now;

                return new JobApplicationListItemDto(
                    x.application.Id,
                    x.opportunity.Id,
                    x.opportunity.CompanyName,
                    x.opportunity.Title,
                    x.application.CurrentStage,
                    x.application.AppliedAt,
                    x.application.LastActivityAt,
                    x.application.NextFollowUpAt,
                    x.application.WaitingOn,
                    currentEvaluation?.ObservedScore,
                    currentEvaluation?.Recommendation,
                    isOverdue);
            })
            .Where(x => MatchesFilter(x, filter))
            .OrderByDescending(x => x.IsFollowUpOverdue)
            .ThenBy(x => x.IsFollowUpOverdue ? x.NextFollowUpAt : DateTimeOffset.MaxValue)
            .ThenByDescending(x => x.LastActivityAt)
            .ToList();
    }

    private async Task<JobApplicationDetailsDto?> GetDetailsInternalAsync(
        Func<IQueryable<JobApplication>, Task<JobApplication?>> lookup,
        CancellationToken cancellationToken)
    {
        var application = await lookup(
            dbContext.JobApplications
                .AsNoTracking()
                .Include(x => x.Activities));

        if (application is null)
        {
            return null;
        }

        var opportunity = await dbContext.Opportunities
            .AsNoTracking()
            .Include(x => x.Evaluations)
            .FirstAsync(x => x.Id == application.OpportunityId, cancellationToken);

        var currentEvaluation = opportunity.Evaluations
            .OrderByDescending(e => e.EvaluatedAt.UtcDateTime)
            .ThenByDescending(e => e.Id)
            .FirstOrDefault();

        return new JobApplicationDetailsDto(
            application.Id,
            opportunity.Id,
            opportunity.CompanyName,
            opportunity.Title,
            currentEvaluation?.ObservedScore,
            currentEvaluation?.Recommendation,
            application.CurrentStage,
            application.AppliedAt,
            application.LastActivityAt,
            application.NextFollowUpAt,
            application.WaitingOn,
            application.CurrentContactName,
            application.CurrentContactEmail,
            application.ResumeVersion,
            application.CoverLetterVersion,
            application.ApplicationUrl,
            application.Notes,
            application.Activities
                .OrderByDescending(a => a.OccurredAt.UtcDateTime)
                .ThenByDescending(a => a.Id)
                .Select(a => new ApplicationActivityDto(
                    a.Id,
                    a.OccurredAt,
                    a.Type,
                    a.Summary,
                    a.Details,
                    a.PreviousStage,
                    a.NewStage))
                .ToList());
    }

    private static bool MatchesFilter(JobApplicationListItemDto item, ApplicationListFilter filter)
        => filter switch
        {
            ApplicationListFilter.WaitingOnEmployer => item.WaitingOn == WaitingOn.Employer,
            ApplicationListFilter.WaitingOnMe => item.WaitingOn == WaitingOn.Candidate,
            ApplicationListFilter.Interviewing => item.CurrentStage is ApplicationStage.RecruiterScreen
                or ApplicationStage.HiringManagerInterview
                or ApplicationStage.TechnicalAssessment
                or ApplicationStage.InterviewLoop
                or ApplicationStage.References,
            ApplicationListFilter.Offers => item.CurrentStage == ApplicationStage.Offer,
            ApplicationListFilter.Closed => item.CurrentStage is ApplicationStage.Accepted
                or ApplicationStage.Rejected
                or ApplicationStage.Withdrawn
                or ApplicationStage.Closed,
            _ => item.CurrentStage is not (ApplicationStage.Accepted
                or ApplicationStage.Rejected
                or ApplicationStage.Withdrawn
                or ApplicationStage.Closed)
        };
}
