namespace CareerIntelligence.Application.Opportunities;

public sealed record AiJobPostingExtractionAttemptResult(
    bool Succeeded,
    JobPostingExtractionResult Result,
    JobPostingExtractionWarning? Warning)
{
    public static AiJobPostingExtractionAttemptResult Success(JobPostingExtractionResult result)
        => new(true, result, null);

    public static AiJobPostingExtractionAttemptResult Failure(JobPostingExtractionWarning warning)
        => new(false, JobPostingExtractionResult.Empty, warning);
}
