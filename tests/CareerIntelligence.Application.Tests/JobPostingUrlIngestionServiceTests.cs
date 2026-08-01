using CareerIntelligence.Application.Opportunities;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;

namespace CareerIntelligence.Application.Tests;

public sealed class JobPostingUrlIngestionServiceTests
{
    [Fact]
    public async Task Successful_ingestion_invokes_retrieval_and_existing_extraction_chain()
    {
        var retriever = new FakeRetriever(new WebPageRetrievalResult(
            WebPageRetrievalStatus.Success,
            new Uri("https://example.com/jobs/1"),
            new Uri("https://example.com/jobs/1"),
            new WebPageDocument(new Uri("https://example.com/jobs/1"), "text/html", "<html></html>", "Role"),
            "ok"));
        var extractor = new FakeContentExtractor(new JobPageContentExtractionResult(
            true,
            "Company\nAcme\n\nDescription\nLead engineering teams across product and platform initiatives with strong collaboration, hiring, and delivery ownership.",
            JobPageContentSource.JsonLdJobPosting,
            "Role",
            []));
        var extractService = new FakeExtractService();
        var service = new JobPostingUrlIngestionService(retriever, extractor, extractService, NullLogger<JobPostingUrlIngestionService>.Instance);

        var outcome = await service.IngestAsync(new JobPostingUrlIngestionRequest(new Uri("https://example.com/jobs/1")), CancellationToken.None);

        outcome.IsSuccessful.Should().BeTrue();
        outcome.ContentSource.Should().Be(JobPageContentSource.JsonLdJobPosting);
        extractService.CallCount.Should().Be(1);
        extractService.LastRawPostingText.Should().NotContain("<html");
    }

    [Fact]
    public async Task Failed_retrieval_does_not_invoke_job_extraction()
    {
        var retriever = new FakeRetriever(new WebPageRetrievalResult(
            WebPageRetrievalStatus.NotFound,
            new Uri("https://example.com/jobs/missing"),
            new Uri("https://example.com/jobs/missing"),
            null,
            "The job posting page could not be found. You can paste the posting text instead."));
        var extractor = new FakeContentExtractor(new JobPageContentExtractionResult(false, null, JobPageContentSource.None, null, []));
        var extractService = new FakeExtractService();
        var service = new JobPostingUrlIngestionService(retriever, extractor, extractService, NullLogger<JobPostingUrlIngestionService>.Instance);

        var outcome = await service.IngestAsync(new JobPostingUrlIngestionRequest(new Uri("https://example.com/jobs/missing")), CancellationToken.None);

        outcome.IsSuccessful.Should().BeFalse();
        outcome.Failure!.Code.Should().Be(JobPostingUrlIngestionFailureCode.NotFound);
        extractService.CallCount.Should().Be(0);
    }

    [Fact]
    public async Task Failed_content_extraction_does_not_invoke_ai_chain()
    {
        var retriever = new FakeRetriever(new WebPageRetrievalResult(
            WebPageRetrievalStatus.Success,
            new Uri("https://example.com/jobs/2"),
            new Uri("https://example.com/jobs/2"),
            new WebPageDocument(new Uri("https://example.com/jobs/2"), "text/html", "<html></html>", "Role"),
            "ok"));
        var extractor = new FakeContentExtractor(new JobPageContentExtractionResult(
            false,
            null,
            JobPageContentSource.None,
            "Role",
            [],
            JobPageContentFailureReason.IncompleteContent,
            "The job posting could not be retrieved from this page. You can paste the posting text instead."));
        var extractService = new FakeExtractService();
        var service = new JobPostingUrlIngestionService(retriever, extractor, extractService, NullLogger<JobPostingUrlIngestionService>.Instance);

        var outcome = await service.IngestAsync(new JobPostingUrlIngestionRequest(new Uri("https://example.com/jobs/2")), CancellationToken.None);

        outcome.IsSuccessful.Should().BeFalse();
        outcome.Failure!.Code.Should().Be(JobPostingUrlIngestionFailureCode.ContentExtractionFailed);
        extractService.CallCount.Should().Be(0);
    }

    [Fact]
    public async Task Redirected_url_flows_into_warnings_and_final_url()
    {
        var source = new Uri("https://example.com/jobs/redirect");
        var final = new Uri("https://jobs.example.com/posting/123");
        var retriever = new FakeRetriever(new WebPageRetrievalResult(
            WebPageRetrievalStatus.Success,
            source,
            final,
            new WebPageDocument(final, "text/html", "<html></html>", "Role"),
            "ok",
            RedirectCount: 1));
        var extractor = new FakeContentExtractor(new JobPageContentExtractionResult(
            true,
            "Role\n\nResponsibilities\nLead multiple teams across engineering delivery, planning, hiring, and cross-functional execution with strong communication.",
            JobPageContentSource.HtmlMainContent,
            "Role",
            []));
        var extractService = new FakeExtractService();
        var service = new JobPostingUrlIngestionService(retriever, extractor, extractService, NullLogger<JobPostingUrlIngestionService>.Instance);

        var outcome = await service.IngestAsync(new JobPostingUrlIngestionRequest(source), CancellationToken.None);

        outcome.IsSuccessful.Should().BeTrue();
        outcome.FinalUrl.Should().Be(final);
        outcome.Warnings.Should().ContainSingle(x => x.Code == JobPostingUrlIngestionWarningCode.Redirected);
    }

    private sealed class FakeRetriever(WebPageRetrievalResult result) : IWebPageRetriever
    {
        public Task<WebPageRetrievalResult> RetrieveAsync(Uri sourceUrl, CancellationToken cancellationToken)
            => Task.FromResult(result);
    }

    private sealed class FakeContentExtractor(JobPageContentExtractionResult result) : IJobPageContentExtractor
    {
        public JobPageContentExtractionResult Extract(WebPageDocument document) => result;
    }

    private sealed class FakeExtractService : IExtractJobPostingService
    {
        public int CallCount { get; private set; }
        public string? LastRawPostingText { get; private set; }

        public Task<JobPostingExtractionOutcome> ExtractAsync(string rawPostingText, CancellationToken cancellationToken)
        {
            CallCount++;
            LastRawPostingText = rawPostingText;
            return Task.FromResult(new JobPostingExtractionOutcome(JobPostingExtractionResult.Empty, false, false, []));
        }
    }
}
