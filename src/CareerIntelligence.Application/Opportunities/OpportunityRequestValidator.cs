using CareerIntelligence.Domain;

namespace CareerIntelligence.Application.Opportunities;

internal static class OpportunityRequestValidator
{
    public static void Validate(string companyName, string jobTitle, string rawPostingText, string? sourceUrl)
    {
        if (string.IsNullOrWhiteSpace(companyName) || companyName.Trim().Length is < 2 or > 200)
        {
            throw new ApplicationValidationException("Company name must be between 2 and 200 characters.");
        }

        if (string.IsNullOrWhiteSpace(jobTitle) || jobTitle.Trim().Length is < 2 or > 250)
        {
            throw new ApplicationValidationException("Job title must be between 2 and 250 characters.");
        }

        if (string.IsNullOrWhiteSpace(rawPostingText) || rawPostingText.Trim().Length < 100)
        {
            throw new ApplicationValidationException("Job-posting text must be at least 100 characters.");
        }

        if (!string.IsNullOrWhiteSpace(sourceUrl)
            && (!Uri.TryCreate(sourceUrl, UriKind.Absolute, out var uri)
                || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)))
        {
            throw new ApplicationValidationException("Source URL must be an absolute HTTP or HTTPS URL.");
        }
    }

    public static bool RequiresReevaluation(Opportunity opportunity, EditOpportunityRequest request)
        => !string.Equals(OpportunityContentHasher.Normalize(opportunity.CompanyName), OpportunityContentHasher.Normalize(request.CompanyName), StringComparison.Ordinal)
            || !string.Equals(OpportunityContentHasher.Normalize(opportunity.Title), OpportunityContentHasher.Normalize(request.JobTitle), StringComparison.Ordinal)
            || !string.Equals(OpportunityContentHasher.Normalize(opportunity.RawPostingText), OpportunityContentHasher.Normalize(request.RawPostingText), StringComparison.Ordinal)
            || !string.Equals(OpportunityContentHasher.Normalize(opportunity.LocationText), OpportunityContentHasher.Normalize(request.LocationText), StringComparison.Ordinal);
}
