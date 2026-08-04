using Microsoft.Extensions.Logging;

namespace CareerIntelligence.Application.Opportunities;

public sealed class JobPostingUrlIngestionService(
    IWebPageRetriever webPageRetriever,
    IJobPageContentExtractor contentExtractor,
    IExtractJobPostingService extractJobPostingService,
    ILogger<JobPostingUrlIngestionService> logger) : IJobPostingUrlIngestionService
{
    public async Task<JobPostingUrlIngestionOutcome> IngestAsync(
        JobPostingUrlIngestionRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (!IsSupportedScheme(request.SourceUrl))
        {
            return Failure(
                request.SourceUrl,
                JobPostingUrlIngestionFailureCode.UnsupportedScheme,
                "Only public HTTP and HTTPS job-posting URLs are supported.");
        }

        if (!string.IsNullOrWhiteSpace(request.SourceUrl.UserInfo))
        {
            return Failure(
                request.SourceUrl,
                JobPostingUrlIngestionFailureCode.InvalidUrl,
                "The job posting URL is invalid. Enter a public job URL instead.");
        }

        var retrievalResult = await webPageRetriever.RetrieveAsync(request.SourceUrl, cancellationToken);
        if (retrievalResult.Status != WebPageRetrievalStatus.Success || retrievalResult.Document is null)
        {
            logger.LogInformation(
                "Job URL ingestion failed during retrieval for {SourceUrl}. Status={Status} FinalUrl={FinalUrl}.",
                SanitizeUrl(request.SourceUrl),
                retrievalResult.Status,
                retrievalResult.FinalUrl is null ? null : SanitizeUrl(retrievalResult.FinalUrl));

            return Failure(
                request.SourceUrl,
                retrievalResult.FinalUrl,
                MapFailureCode(retrievalResult.Status),
                retrievalResult.Message,
                []);
        }

        var extractionResult = contentExtractor.Extract(retrievalResult.Document);
        if (!extractionResult.IsSuccessful || string.IsNullOrWhiteSpace(extractionResult.ExtractedText))
        {
            logger.LogInformation(
                "Job URL ingestion failed during content extraction for {FinalUrl}. Source={ContentSource} FailureReason={FailureReason}.",
                SanitizeUrl(retrievalResult.Document.FinalUrl),
                extractionResult.Source,
                extractionResult.FailureReason);

            return Failure(
                request.SourceUrl,
                retrievalResult.Document.FinalUrl,
                MapFailureCode(extractionResult.FailureReason),
                extractionResult.FailureMessage ?? "The job posting could not be retrieved from this page. You can paste the posting text instead.",
                MapWarnings(retrievalResult, extractionResult));
        }

        var proposal = await extractJobPostingService.ExtractAsync(extractionResult.ExtractedText, cancellationToken);
        proposal = proposal with
        {
            Result = proposal.Result.MergeWithMetadataHints(extractionResult.MetadataHints)
        };
        var warnings = MapWarnings(retrievalResult, extractionResult);

        logger.LogInformation(
            "Job URL ingestion succeeded for {FinalUrl}. ContentSource={ContentSource} RedirectCount={RedirectCount}.",
            SanitizeUrl(retrievalResult.Document.FinalUrl),
            extractionResult.Source,
            retrievalResult.RedirectCount);

        return new JobPostingUrlIngestionOutcome(
            true,
            request.SourceUrl,
            retrievalResult.Document.FinalUrl,
            extractionResult.ExtractedText,
            proposal,
            extractionResult.Source,
            warnings,
            null);
    }

    private static bool IsSupportedScheme(Uri uri)
        => string.Equals(uri.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase)
            || string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase);

    private static JobPostingUrlIngestionOutcome Failure(
        Uri sourceUrl,
        JobPostingUrlIngestionFailureCode code,
        string message)
        => Failure(sourceUrl, null, code, message, []);

    private static JobPostingUrlIngestionOutcome Failure(
        Uri sourceUrl,
        Uri? finalUrl,
        JobPostingUrlIngestionFailureCode code,
        string message,
        IReadOnlyList<JobPostingUrlIngestionWarning> warnings)
        => new(
            false,
            sourceUrl,
            finalUrl,
            null,
            null,
            JobPageContentSource.None,
            warnings,
            new JobPostingUrlIngestionFailure(code, message));

    private static IReadOnlyList<JobPostingUrlIngestionWarning> MapWarnings(
        WebPageRetrievalResult retrievalResult,
        JobPageContentExtractionResult extractionResult)
    {
        var warnings = new List<JobPostingUrlIngestionWarning>();

        if (retrievalResult.FinalUrl is not null
            && retrievalResult.FinalUrl != retrievalResult.SourceUrl)
        {
            warnings.Add(new JobPostingUrlIngestionWarning(
                JobPostingUrlIngestionWarningCode.Redirected,
                "The URL redirected before the posting content was retrieved."));
        }

        foreach (var warning in extractionResult.Warnings)
        {
            warnings.Add(warning.Code switch
            {
                JobPageContentWarningCode.MalformedJsonLdIgnored => new JobPostingUrlIngestionWarning(
                    JobPostingUrlIngestionWarningCode.MalformedStructuredDataIgnored,
                    warning.Message),
                JobPageContentWarningCode.MultipleJobPostingsDetected => new JobPostingUrlIngestionWarning(
                    JobPostingUrlIngestionWarningCode.MultipleJobPostingsDetected,
                    warning.Message),
                JobPageContentWarningCode.DynamicPageLikely => new JobPostingUrlIngestionWarning(
                    JobPostingUrlIngestionWarningCode.DynamicPageLikely,
                    warning.Message),
                _ => new JobPostingUrlIngestionWarning(
                    JobPostingUrlIngestionWarningCode.ContentMayBeIncomplete,
                    warning.Message)
            });
        }

        return warnings;
    }

    private static JobPostingUrlIngestionFailureCode MapFailureCode(WebPageRetrievalStatus status)
        => status switch
        {
            WebPageRetrievalStatus.InvalidUrl => JobPostingUrlIngestionFailureCode.InvalidUrl,
            WebPageRetrievalStatus.UnsupportedScheme => JobPostingUrlIngestionFailureCode.UnsupportedScheme,
            WebPageRetrievalStatus.BlockedDestination => JobPostingUrlIngestionFailureCode.BlockedDestination,
            WebPageRetrievalStatus.Timeout => JobPostingUrlIngestionFailureCode.Timeout,
            WebPageRetrievalStatus.ResponseTooLarge => JobPostingUrlIngestionFailureCode.ResponseTooLarge,
            WebPageRetrievalStatus.UnsupportedContentType => JobPostingUrlIngestionFailureCode.UnsupportedContentType,
            WebPageRetrievalStatus.TooManyRedirects => JobPostingUrlIngestionFailureCode.TooManyRedirects,
            WebPageRetrievalStatus.NotFound => JobPostingUrlIngestionFailureCode.NotFound,
            WebPageRetrievalStatus.AccessDenied => JobPostingUrlIngestionFailureCode.AccessDenied,
            WebPageRetrievalStatus.AuthenticationRequired => JobPostingUrlIngestionFailureCode.AuthenticationRequired,
            WebPageRetrievalStatus.ChallengePage => JobPostingUrlIngestionFailureCode.ChallengePage,
            WebPageRetrievalStatus.EmptyContent => JobPostingUrlIngestionFailureCode.EmptyContent,
            WebPageRetrievalStatus.NetworkFailure => JobPostingUrlIngestionFailureCode.NetworkFailure,
            _ => JobPostingUrlIngestionFailureCode.Failed
        };

    private static JobPostingUrlIngestionFailureCode MapFailureCode(JobPageContentFailureReason? reason)
        => reason switch
        {
            JobPageContentFailureReason.ChallengePage => JobPostingUrlIngestionFailureCode.ChallengePage,
            JobPageContentFailureReason.AuthenticationRequired => JobPostingUrlIngestionFailureCode.AuthenticationRequired,
            JobPageContentFailureReason.AccessDenied => JobPostingUrlIngestionFailureCode.AccessDenied,
            JobPageContentFailureReason.EmptyContent => JobPostingUrlIngestionFailureCode.EmptyContent,
            JobPageContentFailureReason.IncompleteContent => JobPostingUrlIngestionFailureCode.ContentExtractionFailed,
            _ => JobPostingUrlIngestionFailureCode.ContentExtractionFailed
        };

    private static string SanitizeUrl(Uri uri)
        => uri.GetLeftPart(UriPartial.Path);
}
