using System.Net;
using System.Net.Http.Headers;
using System.Text;
using CareerIntelligence.Application.Opportunities;
using Microsoft.Extensions.Logging;

namespace CareerIntelligence.Infrastructure.WebIngestion;

internal sealed class JobPageRetriever(
    HttpClient httpClient,
    JobPageRetrievalOptions options,
    IHostAddressResolver hostAddressResolver,
    ILogger<JobPageRetriever> logger) : IWebPageRetriever
{
    private static readonly HashSet<string> SupportedContentTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "text/html",
        "application/xhtml+xml",
        "text/plain"
    };

    public async Task<WebPageRetrievalResult> RetrieveAsync(Uri sourceUrl, CancellationToken cancellationToken)
    {
        if (!sourceUrl.IsAbsoluteUri)
        {
            return Failure(WebPageRetrievalStatus.InvalidUrl, sourceUrl, null, "The job posting URL is invalid. Enter a public job URL instead.");
        }

        if (!string.Equals(sourceUrl.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase)
            && !string.Equals(sourceUrl.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
        {
            return Failure(WebPageRetrievalStatus.UnsupportedScheme, sourceUrl, null, "Only public HTTP and HTTPS job-posting URLs are supported.");
        }

        if (!string.IsNullOrWhiteSpace(sourceUrl.UserInfo))
        {
            return Failure(WebPageRetrievalStatus.InvalidUrl, sourceUrl, null, "The job posting URL is invalid. Enter a public job URL instead.");
        }

        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(TimeSpan.FromSeconds(options.TimeoutSeconds));

        Uri currentUrl = sourceUrl;
        var redirectCount = 0;

        while (true)
        {
            try
            {
                if (!await UrlSafetyGuards.IsAllowedDestinationAsync(currentUrl, hostAddressResolver, timeoutCts.Token))
                {
                    return Failure(WebPageRetrievalStatus.BlockedDestination, sourceUrl, currentUrl, "This destination is not allowed. Please paste the posting text instead.", redirectCount);
                }
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                return Failure(WebPageRetrievalStatus.Timeout, sourceUrl, currentUrl, "The job posting could not be retrieved in time. You can paste the posting text instead.", redirectCount);
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Failed to resolve or validate destination for {Url}.", SanitizeUrl(currentUrl));
                return Failure(WebPageRetrievalStatus.NetworkFailure, sourceUrl, currentUrl, "The job posting could not be retrieved from this page. You can paste the posting text instead.", redirectCount);
            }

            using var request = new HttpRequestMessage(HttpMethod.Get, currentUrl);

            try
            {
                using var response = await httpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeoutCts.Token);
                if (IsRedirect(response.StatusCode))
                {
                    if (++redirectCount > options.MaximumRedirects)
                    {
                        return Failure(WebPageRetrievalStatus.TooManyRedirects, sourceUrl, currentUrl, "The job posting redirected too many times. You can paste the posting text instead.", redirectCount);
                    }

                    var redirectedUrl = ResolveRedirectUri(currentUrl, response.Headers.Location);
                    if (redirectedUrl is null)
                    {
                        return Failure(WebPageRetrievalStatus.Failed, sourceUrl, currentUrl, "The job posting could not be retrieved from this page. You can paste the posting text instead.", redirectCount);
                    }

                    currentUrl = redirectedUrl;
                    continue;
                }

                var statusFailure = MapStatusFailure(sourceUrl, currentUrl, response.StatusCode, redirectCount);
                if (statusFailure is not null)
                {
                    return statusFailure;
                }

                var contentType = response.Content.Headers.ContentType?.MediaType;
                if (string.IsNullOrWhiteSpace(contentType) || !SupportedContentTypes.Contains(contentType))
                {
                    return Failure(WebPageRetrievalStatus.UnsupportedContentType, sourceUrl, currentUrl, "This page did not return supported job-posting content. Please paste the posting text instead.", redirectCount);
                }

                var bodyBytes = await ReadLimitedBytesAsync(response, timeoutCts.Token);
                if (bodyBytes is null)
                {
                    return Failure(WebPageRetrievalStatus.ResponseTooLarge, sourceUrl, currentUrl, "This page was too large to retrieve safely. Please paste the posting text instead.", redirectCount);
                }

                if (bodyBytes.Length == 0)
                {
                    return Failure(WebPageRetrievalStatus.EmptyContent, sourceUrl, currentUrl, "This page did not contain a complete public job posting. Please paste the posting text instead.", redirectCount, 0);
                }

                var content = DecodeBody(bodyBytes, response.Content.Headers.ContentType);
                if (string.IsNullOrWhiteSpace(content))
                {
                    return Failure(WebPageRetrievalStatus.EmptyContent, sourceUrl, currentUrl, "This page did not contain a complete public job posting. Please paste the posting text instead.", redirectCount, bodyBytes.Length);
                }

                await DumpRetrievedContentAsync(currentUrl, contentType, content, timeoutCts.Token);

                logger.LogInformation(
                    "Retrieved job page {Url}. ContentType={ContentType} Bytes={Bytes} RedirectCount={RedirectCount}.",
                    SanitizeUrl(currentUrl),
                    contentType,
                    bodyBytes.Length,
                    redirectCount);

                return new WebPageRetrievalResult(
                    WebPageRetrievalStatus.Success,
                    sourceUrl,
                    currentUrl,
                    new WebPageDocument(currentUrl, contentType, content, null),
                    "Success",
                    redirectCount,
                    bodyBytes.Length);
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                return Failure(WebPageRetrievalStatus.Timeout, sourceUrl, currentUrl, "The job posting could not be retrieved in time. You can paste the posting text instead.", redirectCount);
            }
            catch (HttpRequestException ex)
            {
                logger.LogWarning(ex, "Network failure retrieving job page {Url}.", SanitizeUrl(currentUrl));
                return Failure(WebPageRetrievalStatus.NetworkFailure, sourceUrl, currentUrl, "The job posting could not be retrieved from this page. You can paste the posting text instead.", redirectCount);
            }
        }
    }

    private async Task<byte[]?> ReadLimitedBytesAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        await using var buffer = new MemoryStream();
        var chunk = new byte[8192];
        int bytesRead;
        long totalBytes = 0;

        while ((bytesRead = await stream.ReadAsync(chunk, cancellationToken)) > 0)
        {
            totalBytes += bytesRead;
            if (totalBytes > options.MaximumResponseBytes)
            {
                return null;
            }

            await buffer.WriteAsync(chunk.AsMemory(0, bytesRead), cancellationToken);
        }

        return buffer.ToArray();
    }

    private static string DecodeBody(byte[] bodyBytes, MediaTypeHeaderValue? contentType)
    {
        if (!string.IsNullOrWhiteSpace(contentType?.CharSet))
        {
            try
            {
                return Encoding.GetEncoding(contentType.CharSet!).GetString(bodyBytes);
            }
            catch (ArgumentException)
            {
            }
        }

        return Encoding.UTF8.GetString(bodyBytes);
    }

    private async Task DumpRetrievedContentAsync(
        Uri currentUrl,
        string? contentType,
        string content,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(options.DebugDumpDirectory))
        {
            return;
        }

        try
        {
            var dumpDirectory = Path.GetFullPath(options.DebugDumpDirectory);
            Directory.CreateDirectory(dumpDirectory);

            var extension = string.Equals(contentType, "text/plain", StringComparison.OrdinalIgnoreCase)
                ? ".txt"
                : ".html";

            var safeStem = BuildSafeFileStem(currentUrl);
            var latestPath = Path.Combine(dumpDirectory, $"latest{extension}");
            var timestampedPath = Path.Combine(
                dumpDirectory,
                $"{DateTimeOffset.UtcNow:yyyyMMdd-HHmmss}-{safeStem}{extension}");

            await File.WriteAllTextAsync(latestPath, content, Encoding.UTF8, cancellationToken);
            await File.WriteAllTextAsync(timestampedPath, content, Encoding.UTF8, cancellationToken);

            logger.LogInformation(
                "Wrote raw retrieved job page dump to {LatestPath} and {TimestampedPath}.",
                latestPath,
                timestampedPath);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Failed to write raw retrieved job page dump for {Url}.", SanitizeUrl(currentUrl));
        }
    }

    private static string BuildSafeFileStem(Uri uri)
    {
        var raw = $"{uri.Host}{uri.AbsolutePath}".Trim('/').Replace('/', '-');
        var invalid = Path.GetInvalidFileNameChars();
        var cleaned = new string(raw.Select(ch => invalid.Contains(ch) ? '-' : ch).ToArray());
        return string.IsNullOrWhiteSpace(cleaned) ? "job-page" : cleaned;
    }

    private static WebPageRetrievalResult? MapStatusFailure(
        Uri sourceUrl,
        Uri currentUrl,
        HttpStatusCode statusCode,
        int redirectCount)
        => statusCode switch
        {
            HttpStatusCode.NotFound => Failure(WebPageRetrievalStatus.NotFound, sourceUrl, currentUrl, "The job posting page could not be found. You can paste the posting text instead.", redirectCount),
            HttpStatusCode.Unauthorized => Failure(WebPageRetrievalStatus.AuthenticationRequired, sourceUrl, currentUrl, "This page requires authentication. Please paste the posting text instead.", redirectCount),
            HttpStatusCode.Forbidden => Failure(WebPageRetrievalStatus.AccessDenied, sourceUrl, currentUrl, "Access to this page was denied. Please paste the posting text instead.", redirectCount),
            (HttpStatusCode)429 => Failure(WebPageRetrievalStatus.ChallengePage, sourceUrl, currentUrl, "This page could not be retrieved as a complete public job posting. Please paste the posting text instead.", redirectCount),
            var status when (int)status >= 400 => Failure(WebPageRetrievalStatus.Failed, sourceUrl, currentUrl, "The job posting could not be retrieved from this page. You can paste the posting text instead.", redirectCount),
            _ => null
        };

    private static bool IsRedirect(HttpStatusCode statusCode)
        => statusCode is HttpStatusCode.Moved
            or HttpStatusCode.Redirect
            or HttpStatusCode.RedirectMethod
            or HttpStatusCode.RedirectKeepVerb
            or HttpStatusCode.TemporaryRedirect
            or HttpStatusCode.PermanentRedirect;

    private static Uri? ResolveRedirectUri(Uri currentUrl, Uri? location)
    {
        if (location is null)
        {
            return null;
        }

        return location.IsAbsoluteUri ? location : new Uri(currentUrl, location);
    }

    private static WebPageRetrievalResult Failure(
        WebPageRetrievalStatus status,
        Uri sourceUrl,
        Uri? finalUrl,
        string message,
        int redirectCount = 0,
        long? bytes = null)
        => new(status, sourceUrl, finalUrl, null, message, redirectCount, bytes);

    private static string SanitizeUrl(Uri uri)
        => uri.GetLeftPart(UriPartial.Path);
}
