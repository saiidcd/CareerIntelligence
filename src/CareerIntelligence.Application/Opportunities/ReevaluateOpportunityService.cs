using CareerIntelligence.Application.Abstractions;
using CareerIntelligence.Domain;

namespace CareerIntelligence.Application.Opportunities;

public sealed class ReevaluateOpportunityService(
    IOpportunityStore opportunityStore,
    ICareerProfileStore careerProfileStore,
    IOpportunityEvaluator evaluator,
    ISystemClock systemClock) : IReevaluateOpportunityService
{
    public async Task<ReevaluateOpportunityResult> ReevaluateAsync(
        Guid opportunityId,
        CancellationToken cancellationToken)
    {
        var opportunity = await opportunityStore.GetByIdAsync(opportunityId, cancellationToken);
        if (opportunity is null)
        {
            return new ReevaluateOpportunityResult(ReevaluateOpportunityOutcome.NotFound, null, null);
        }

        var profile = await careerProfileStore.GetActiveAsync(cancellationToken);
        var evaluation = evaluator.Evaluate(
            opportunity,
            profile,
            systemClock.UtcNow,
            EvaluationTrigger.ManualReevaluation,
            DeterministicOpportunityEvaluator.CurrentEvaluatorVersion);
        opportunity.AttachEvaluation(evaluation);
        opportunityStore.TrackNewEvaluation(evaluation);

        await opportunityStore.SaveChangesAsync(cancellationToken);

        return new ReevaluateOpportunityResult(ReevaluateOpportunityOutcome.Success, opportunityId, evaluation.Id);
    }
}
