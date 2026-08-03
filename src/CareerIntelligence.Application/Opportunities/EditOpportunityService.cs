using CareerIntelligence.Application.Abstractions;
using CareerIntelligence.Domain;

namespace CareerIntelligence.Application.Opportunities;

public sealed class EditOpportunityService(
    IOpportunityStore opportunityStore,
    ICareerProfileStore careerProfileStore,
    IOpportunityEvaluator evaluator,
    ISystemClock systemClock) : IEditOpportunityService
{
    public async Task<EditOpportunityResult> EditAsync(
        Guid opportunityId,
        EditOpportunityRequest request,
        CancellationToken cancellationToken)
    {
        var opportunity = await opportunityStore.GetByIdAsync(opportunityId, cancellationToken);
        if (opportunity is null)
        {
            return new EditOpportunityResult(EditOpportunityOutcome.NotFound, null, null, false);
        }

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
        var duplicate = await opportunityStore.FindOtherByContentHashAsync(opportunityId, hash, cancellationToken);
        if (duplicate is not null)
        {
            return new EditOpportunityResult(EditOpportunityOutcome.Duplicate, opportunityId, null, false);
        }

        var requiresReevaluation = OpportunityRequestValidator.RequiresReevaluation(opportunity, request);
        opportunity.UpdateDetails(details, systemClock.UtcNow);

        Guid? evaluationId = null;

        await using var transaction = await opportunityStore.BeginTransactionAsync(cancellationToken);

        if (requiresReevaluation)
        {
            var profile = await careerProfileStore.GetActiveAsync(cancellationToken);
            var evaluation = evaluator.Evaluate(
                opportunity,
                profile,
                systemClock.UtcNow,
                EvaluationTrigger.OpportunityEdited,
                DeterministicOpportunityEvaluator.CurrentEvaluatorVersion);
            opportunity.AttachEvaluation(evaluation);
            opportunityStore.TrackNewEvaluation(evaluation);
            evaluationId = evaluation.Id;
        }

        try
        {
            await opportunityStore.SaveChangesAsync(cancellationToken);
        }
        catch (DuplicateOpportunityException)
        {
            return new EditOpportunityResult(EditOpportunityOutcome.Duplicate, opportunityId, null, false);
        }

        await transaction.CommitAsync(cancellationToken);

        return new EditOpportunityResult(EditOpportunityOutcome.Success, opportunity.Id, evaluationId, requiresReevaluation);
    }
}
