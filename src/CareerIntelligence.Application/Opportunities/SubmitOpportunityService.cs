using CareerIntelligence.Application.Abstractions;
using CareerIntelligence.Domain;

namespace CareerIntelligence.Application.Opportunities;

public sealed class SubmitOpportunityService(
    IOpportunityStore opportunityStore,
    ICareerProfileStore careerProfileStore,
    IOpportunityEvaluator evaluator,
    ISystemClock systemClock) : ISubmitOpportunityService
{
    public async Task<SubmitOpportunityResult> SubmitAsync(SubmitOpportunityRequest request, CancellationToken cancellationToken)
    {
        OpportunityRequestValidator.Validate(request.CompanyName, request.JobTitle, request.RawPostingText, request.SourceUrl);

        var hash = OpportunityContentHasher.ComputeHash(request.CompanyName, request.JobTitle, request.RawPostingText);
        var existing = await opportunityStore.FindByContentHashAsync(hash, cancellationToken);
        if (existing is not null)
        {
            return new SubmitOpportunityResult(existing.Id, true);
        }

        var profile = await careerProfileStore.GetActiveAsync(cancellationToken);

        await using var transaction = await opportunityStore.BeginTransactionAsync(cancellationToken);

        existing = await opportunityStore.FindByContentHashAsync(hash, cancellationToken);
        if (existing is not null)
        {
            return new SubmitOpportunityResult(existing.Id, true);
        }

        var opportunity = new Opportunity(
            Guid.NewGuid(),
            request.CompanyName,
            request.JobTitle,
            request.RawPostingText,
            request.LocationText,
            request.SourceUrl,
            hash,
            systemClock.UtcNow);

        var evaluation = evaluator.Evaluate(
            opportunity,
            profile,
            systemClock.UtcNow,
            EvaluationTrigger.InitialSubmission,
            DeterministicOpportunityEvaluator.CurrentEvaluatorVersion);
        opportunity.AttachEvaluation(evaluation);

        try
        {
            await opportunityStore.AddAsync(opportunity, cancellationToken);
            await opportunityStore.SaveChangesAsync(cancellationToken);
        }
        catch (DuplicateOpportunityException)
        {
            existing = await opportunityStore.FindByContentHashAsync(hash, cancellationToken);
            if (existing is not null)
            {
                return new SubmitOpportunityResult(existing.Id, true);
            }

            throw;
        }

        await transaction.CommitAsync(cancellationToken);

        return new SubmitOpportunityResult(opportunity.Id, false);
    }
}
