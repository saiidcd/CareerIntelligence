using CareerIntelligence.Domain;

namespace CareerIntelligence.Application.Opportunities;

internal static class OpportunityRequestValidator
{
    private const int StructuredSnippetMaxLength = 1200;

    public static void ValidateRawPostingText(string rawPostingText)
    {
        if (string.IsNullOrWhiteSpace(rawPostingText) || rawPostingText.Trim().Length < 100)
        {
            throw new ApplicationValidationException("Job-posting text must be at least 100 characters.");
        }
    }

    public static void ValidateSourceUrl(string? sourceUrl)
    {
        if (!string.IsNullOrWhiteSpace(sourceUrl)
            && (!Uri.TryCreate(sourceUrl, UriKind.Absolute, out var uri)
                || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)))
        {
            throw new ApplicationValidationException("Source URL must be an absolute HTTP or HTTPS URL.");
        }
    }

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

        ValidateRawPostingText(rawPostingText);
        ValidateSourceUrl(sourceUrl);
    }

    public static void ValidateStructuredFields(
        WorkArrangement workArrangement,
        EmploymentType employmentType,
        decimal? minimumBaseSalary,
        decimal? maximumBaseSalary,
        string? compensationCurrency)
    {
        if (!Enum.IsDefined(workArrangement))
        {
            throw new ApplicationValidationException("Work arrangement is invalid.");
        }

        if (!Enum.IsDefined(employmentType))
        {
            throw new ApplicationValidationException("Employment type is invalid.");
        }

        if (minimumBaseSalary is < 0 || maximumBaseSalary is < 0)
        {
            throw new ApplicationValidationException("Salary values must be non-negative.");
        }

        if (minimumBaseSalary is not null && maximumBaseSalary is not null && maximumBaseSalary < minimumBaseSalary)
        {
            throw new ApplicationValidationException("Maximum base salary cannot be less than minimum base salary.");
        }

        if (!string.IsNullOrWhiteSpace(compensationCurrency))
        {
            var trimmed = compensationCurrency.Trim();
            if (trimmed.Length != 3 || trimmed.Any(ch => !char.IsAsciiLetter(ch)) || trimmed != trimmed.ToUpperInvariant())
            {
                throw new ApplicationValidationException("Compensation currency must be a three-letter uppercase code.");
            }
        }
    }

    public static OpportunityDetailsInput CreateDetailsInput(
        string companyName,
        string jobTitle,
        string rawPostingText,
        string? locationText,
        string? sourceUrl,
        WorkArrangement workArrangement,
        EmploymentType employmentType,
        string? remotePolicyText,
        string? compensationText,
        decimal? minimumBaseSalary,
        decimal? maximumBaseSalary,
        string? compensationCurrency,
        string? responsibilitiesText,
        string? requiredQualificationsText,
        string? preferredQualificationsText,
        string contentHash)
    {
        Validate(companyName, jobTitle, rawPostingText, sourceUrl);
        ValidateStructuredFields(workArrangement, employmentType, minimumBaseSalary, maximumBaseSalary, compensationCurrency);

        return new OpportunityDetailsInput(
            companyName,
            jobTitle,
            rawPostingText,
            locationText,
            sourceUrl,
            workArrangement,
            employmentType,
            TrimStructuredSnippet(remotePolicyText),
            TrimStructuredSnippet(compensationText),
            minimumBaseSalary,
            maximumBaseSalary,
            compensationCurrency,
            responsibilitiesText,
            requiredQualificationsText,
            preferredQualificationsText,
            contentHash);
    }

    public static bool RequiresReevaluation(Opportunity opportunity, EditOpportunityRequest request)
        => !string.Equals(OpportunityContentHasher.Normalize(opportunity.CompanyName), OpportunityContentHasher.Normalize(request.CompanyName), StringComparison.Ordinal)
            || !string.Equals(OpportunityContentHasher.Normalize(opportunity.Title), OpportunityContentHasher.Normalize(request.JobTitle), StringComparison.Ordinal)
            || !string.Equals(OpportunityContentHasher.Normalize(opportunity.RawPostingText), OpportunityContentHasher.Normalize(request.RawPostingText), StringComparison.Ordinal)
            || !string.Equals(OpportunityContentHasher.Normalize(opportunity.LocationText), OpportunityContentHasher.Normalize(request.LocationText), StringComparison.Ordinal)
            || opportunity.WorkArrangement != request.WorkArrangement
            || opportunity.EmploymentType != request.EmploymentType
            || !string.Equals(OpportunityContentHasher.Normalize(opportunity.RemotePolicyText), OpportunityContentHasher.Normalize(TrimStructuredSnippet(request.RemotePolicyText)), StringComparison.Ordinal)
            || !string.Equals(OpportunityContentHasher.Normalize(opportunity.CompensationText), OpportunityContentHasher.Normalize(TrimStructuredSnippet(request.CompensationText)), StringComparison.Ordinal)
            || opportunity.MinimumBaseSalary != request.MinimumBaseSalary
            || opportunity.MaximumBaseSalary != request.MaximumBaseSalary
            || !string.Equals(OpportunityContentHasher.Normalize(opportunity.CompensationCurrency), OpportunityContentHasher.Normalize(request.CompensationCurrency), StringComparison.Ordinal)
            || !string.Equals(OpportunityContentHasher.Normalize(opportunity.ResponsibilitiesText), OpportunityContentHasher.Normalize(request.ResponsibilitiesText), StringComparison.Ordinal)
            || !string.Equals(OpportunityContentHasher.Normalize(opportunity.RequiredQualificationsText), OpportunityContentHasher.Normalize(request.RequiredQualificationsText), StringComparison.Ordinal)
            || !string.Equals(OpportunityContentHasher.Normalize(opportunity.PreferredQualificationsText), OpportunityContentHasher.Normalize(request.PreferredQualificationsText), StringComparison.Ordinal);

    private static string? TrimStructuredSnippet(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return value;
        }

        var trimmed = value.Trim();
        return trimmed.Length <= StructuredSnippetMaxLength
            ? trimmed
            : trimmed[..StructuredSnippetMaxLength].TrimEnd();
    }
}
