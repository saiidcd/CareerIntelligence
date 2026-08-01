namespace CareerIntelligence.Application.Opportunities;

public sealed class ExtractJobPostingService(IJobPostingExtractionProvider extractionProvider) : IExtractJobPostingService
{
    public async Task<JobPostingExtractionOutcome> ExtractAsync(string rawPostingText, CancellationToken cancellationToken)
    {
        OpportunityRequestValidator.ValidateRawPostingText(rawPostingText);

        var outcome = await extractionProvider.ExtractAsync(
            new JobPostingExtractionRequest(rawPostingText),
            cancellationToken);

        return outcome;
    }
}
