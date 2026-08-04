using CareerIntelligence.Application.Opportunities;
using CareerIntelligence.Domain;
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
            IsSuccessful: true,
            ExtractedText: "Company\nAcme\n\nDescription\nLead engineering teams across product and platform initiatives with strong collaboration, hiring, and delivery ownership.",
            Source: JobPageContentSource.JsonLdJobPosting,
            PageTitle: "Role",
            Warnings: []));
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
        var extractor = new FakeContentExtractor(new JobPageContentExtractionResult(
            IsSuccessful: false,
            ExtractedText: null,
            Source: JobPageContentSource.None,
            PageTitle: null,
            Warnings: []));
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
            IsSuccessful: false,
            ExtractedText: null,
            Source: JobPageContentSource.None,
            PageTitle: "Role",
            Warnings: [],
            MetadataHints: null,
            FailureReason: JobPageContentFailureReason.IncompleteContent,
            FailureMessage: "The job posting could not be retrieved from this page. You can paste the posting text instead."));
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
            IsSuccessful: true,
            ExtractedText: "Role\n\nResponsibilities\nLead multiple teams across engineering delivery, planning, hiring, and cross-functional execution with strong communication.",
            Source: JobPageContentSource.HtmlMainContent,
            PageTitle: "Role",
            Warnings: []));
        var extractService = new FakeExtractService();
        var service = new JobPostingUrlIngestionService(retriever, extractor, extractService, NullLogger<JobPostingUrlIngestionService>.Instance);

        var outcome = await service.IngestAsync(new JobPostingUrlIngestionRequest(source), CancellationToken.None);

        outcome.IsSuccessful.Should().BeTrue();
        outcome.FinalUrl.Should().Be(final);
        outcome.Warnings.Should().ContainSingle(x => x.Code == JobPostingUrlIngestionWarningCode.Redirected);
    }

    [Fact]
    public async Task Metadata_hints_outrank_weaker_description_inference_during_ingestion()
    {
        var retriever = new FakeRetriever(new WebPageRetrievalResult(
            WebPageRetrievalStatus.Success,
            new Uri("https://example.com/jobs/3"),
            new Uri("https://example.com/jobs/3"),
            new WebPageDocument(new Uri("https://example.com/jobs/3"), "text/html", "<html></html>", "Role"),
            "ok"));

        var extractionResult = new JobPageContentExtractionResult(
            IsSuccessful: true,
            ExtractedText: "ThumbtackToronto, Ontario, Canada\nExpected salary ranges\nFor candidates living in Ontario and British Columbia, the expected salary range for the role is currently $231,200.00 - $299,200.00.",
            Source: JobPageContentSource.HtmlMainContent,
            PageTitle: "Role",
            Warnings: [],
            MetadataHints: new JobPageMetadataHints(
                new ExtractedField<string>("Thumbtack", ExtractionConfidence.High, ExtractionSource.Deterministic, "Thumbtack"),
                new ExtractedField<string>("Senior Engineering Manager, Pro Feedback and Targeting", ExtractionConfidence.High, ExtractionSource.Deterministic, "Senior Engineering Manager, Pro Feedback and Targeting"),
                new ExtractedField<string>("Toronto, Ontario, Canada", ExtractionConfidence.High, ExtractionSource.Deterministic, "Toronto, Ontario, Canada"),
                new ExtractedField<WorkArrangement>(WorkArrangement.Remote, ExtractionConfidence.High, ExtractionSource.Deterministic, "Remote"),
                new ExtractedField<EmploymentType>(EmploymentType.FullTime, ExtractionConfidence.High, ExtractionSource.Deterministic, "Full-time")));
        var extractor = new FakeContentExtractor(extractionResult);

        var proposal = new JobPostingExtractionOutcome(
            new JobPostingExtractionResult(
                new ExtractedField<string>("ThumbtackToronto, Ontario, Canada", ExtractionConfidence.Low, ExtractionSource.Deterministic, "ThumbtackToronto, Ontario, Canada"),
                new ExtractedField<string>("2+ years of experience in an engineering management role.", ExtractionConfidence.Medium, ExtractionSource.Deterministic, "2+ years of experience in an engineering management role."),
                new ExtractedField<string>(null, ExtractionConfidence.None, ExtractionSource.None, null),
                new ExtractedField<WorkArrangement>(WorkArrangement.Unknown, ExtractionConfidence.None, ExtractionSource.None, null),
                new ExtractedField<EmploymentType>(EmploymentType.Unknown, ExtractionConfidence.None, ExtractionSource.None, null),
                new ExtractedField<string>(null, ExtractionConfidence.None, ExtractionSource.None, null),
                new ExtractedCompensation(
                    "For candidates living in Ontario and British Columbia, the expected salary range for the role is currently $231,200.00 - $299,200.00.",
                    231200,
                    299200,
                    null,
                    ExtractionConfidence.High,
                    ExtractionSource.Deterministic,
                    "For candidates living in Ontario and British Columbia, the expected salary range for the role is currently $231,200.00 - $299,200.00."),
                new ExtractedField<string>(null, ExtractionConfidence.None, ExtractionSource.None, null),
                new ExtractedField<string>(null, ExtractionConfidence.None, ExtractionSource.None, null),
                new ExtractedField<string>(null, ExtractionConfidence.None, ExtractionSource.None, null)),
            false,
            false,
            []);

        var extractService = new FakeExtractService(proposal);
        var service = new JobPostingUrlIngestionService(retriever, extractor, extractService, NullLogger<JobPostingUrlIngestionService>.Instance);

        var outcome = await service.IngestAsync(new JobPostingUrlIngestionRequest(new Uri("https://example.com/jobs/3")), CancellationToken.None);

        outcome.IsSuccessful.Should().BeTrue();
        outcome.ExtractionOutcome!.Result.CompanyName.Value.Should().Be("Thumbtack");
        outcome.ExtractionOutcome.Result.Title.Value.Should().Be("Senior Engineering Manager, Pro Feedback and Targeting");
        outcome.ExtractionOutcome.Result.Location.Value.Should().Be("Toronto, Ontario, Canada");
        outcome.ExtractionOutcome.Result.WorkArrangement.Value.Should().Be(WorkArrangement.Remote);
        outcome.ExtractionOutcome.Result.EmploymentType.Value.Should().Be(EmploymentType.FullTime);
        outcome.ExtractionOutcome.Result.Compensation.MinimumBaseSalaryValue.Should().Be(231200);
        outcome.ExtractionOutcome.Result.Compensation.MaximumBaseSalaryValue.Should().Be(299200);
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
        private readonly JobPostingExtractionOutcome _result;

        public FakeExtractService()
            : this(new JobPostingExtractionOutcome(JobPostingExtractionResult.Empty, false, false, []))
        {
        }

        public FakeExtractService(JobPostingExtractionOutcome result)
        {
            _result = result;
        }

        public int CallCount { get; private set; }
        public string? LastRawPostingText { get; private set; }

        public Task<JobPostingExtractionOutcome> ExtractAsync(string rawPostingText, CancellationToken cancellationToken)
        {
            CallCount++;
            LastRawPostingText = rawPostingText;
            return Task.FromResult(_result);
        }
    }
}
