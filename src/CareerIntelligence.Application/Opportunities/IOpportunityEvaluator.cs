using CareerIntelligence.Domain;

namespace CareerIntelligence.Application.Opportunities;

public interface IOpportunityEvaluator
{
    JobEvaluation Evaluate(
        Opportunity opportunity,
        CareerProfile profile,
        DateTimeOffset evaluatedAt,
        EvaluationTrigger trigger,
        string evaluatorVersion);
}
