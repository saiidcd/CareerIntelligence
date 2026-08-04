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
        var hash = OpportunityContentHasher.ComputeHash(request.CompanyName, request.JobTitle, request.RawPostingText);
        var details = OpportunityRequestValidator.CreateDetailsInput(
            request.CompanyName,
            request.JobTitle,
            request.RawPostingText,
            request.LocationText,
            request.SourceUrl,
            request.WorkArrangement,
            request.EmploymentType,
            request.RemotePolicyText,
            request.CompensationText,
            request.MinimumBaseSalary,
            request.MaximumBaseSalary,
            request.CompensationCurrency,
            request.ResponsibilitiesText,
            request.RequiredQualificationsText,
            request.PreferredQualificationsText,
            hash);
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
            details,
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
