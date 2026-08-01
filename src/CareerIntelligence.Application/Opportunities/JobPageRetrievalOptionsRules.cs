namespace CareerIntelligence.Application.Opportunities;

public static class JobPageRetrievalOptionsRules
{
    public static void Validate(JobPageRetrievalOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        if (options.TimeoutSeconds is < 1 or > 60)
        {
            throw new InvalidOperationException("Job page retrieval timeout must be between 1 and 60 seconds.");
        }

        if (options.MaximumResponseBytes is < 10_000 or > 10_000_000)
        {
            throw new InvalidOperationException("Job page retrieval maximum response size must be between 10000 and 10000000 bytes.");
        }

        if (options.MaximumRedirects is < 0 or > 10)
        {
            throw new InvalidOperationException("Job page retrieval redirect limit must be between 0 and 10.");
        }

        if (options.MinimumExtractedTextLength is < 50 or > 10_000)
        {
            throw new InvalidOperationException("Job page retrieval minimum extracted text length must be between 50 and 10000 characters.");
        }
    }
}
