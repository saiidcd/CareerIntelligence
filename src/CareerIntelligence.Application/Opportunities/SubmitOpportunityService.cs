using CareerIntelligence.Application.Abstractions;
using CareerIntelligence.Domain;

namespace CareerIntelligence.Application.Opportunities;

public sealed class SubmitOpportunityService(
    IOpportunityStore opportunityStore,
    ICareerProfileStore careerProfileStore,
    IOpportunityEvaluator evaluator) : ISubmitOpportunityService
{
    public async Task<SubmitOpportunityResult> SubmitAsync(SubmitOpportunityRequest request, CancellationToken cancellationToken)
    {
        Validate(request);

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
            DateTimeOffset.UtcNow);

        var evaluation = evaluator.Evaluate(opportunity, profile, DateTimeOffset.UtcNow);
        opportunity.AttachEvaluation(evaluation, evaluation.EvaluatedAt);

        await opportunityStore.AddAsync(opportunity, cancellationToken);
        await opportunityStore.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return new SubmitOpportunityResult(opportunity.Id, false);
    }

    private static void Validate(SubmitOpportunityRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.CompanyName) || request.CompanyName.Trim().Length is < 2 or > 200)
        {
            throw new ApplicationValidationException("Company name must be between 2 and 200 characters.");
        }

        if (string.IsNullOrWhiteSpace(request.JobTitle) || request.JobTitle.Trim().Length is < 2 or > 250)
        {
            throw new ApplicationValidationException("Job title must be between 2 and 250 characters.");
        }

        if (string.IsNullOrWhiteSpace(request.RawPostingText) || request.RawPostingText.Trim().Length < 100)
        {
            throw new ApplicationValidationException("Job-posting text must be at least 100 characters.");
        }

        if (!string.IsNullOrWhiteSpace(request.SourceUrl)
            && (!Uri.TryCreate(request.SourceUrl, UriKind.Absolute, out var uri)
                || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)))
        {
            throw new ApplicationValidationException("Source URL must be an absolute HTTP or HTTPS URL.");
        }
    }
}
