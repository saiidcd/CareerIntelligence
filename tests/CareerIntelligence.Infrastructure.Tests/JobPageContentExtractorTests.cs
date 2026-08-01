using CareerIntelligence.Application.Opportunities;
using CareerIntelligence.Infrastructure.WebIngestion;
using FluentAssertions;

namespace CareerIntelligence.Infrastructure.Tests;

public sealed class JobPageContentExtractorTests
{
    [Fact]
    public void Json_ld_job_posting_is_preferred_when_available()
    {
        var extractor = new JobPageContentExtractor(new JobPageRetrievalOptions());
        var document = new WebPageDocument(
            new Uri("https://example.com/jobs/1"),
            "text/html",
            """
            <html>
              <head>
                <title>Director of Engineering</title>
                <script type="application/ld+json">
                {
                  "@context": "https://schema.org",
                  "@type": "JobPosting",
                  "title": "Director of Engineering",
                  "description": "<p>Responsibilities include leading multiple engineering teams, planning roadmap delivery, partnering across product and design, and hiring strong managers.</p><p>Qualifications include experience with platform engineering, delivery execution, coaching, and cross-functional communication.</p>",
                  "hiringOrganization": { "name": "Acme" },
                  "jobLocationType": "Remote"
                }
                </script>
              </head>
              <body><main>Fallback text</main></body>
            </html>
            """,
            null);

        var result = extractor.Extract(document);

        result.IsSuccessful.Should().BeTrue();
        result.Source.Should().Be(JobPageContentSource.JsonLdJobPosting);
        result.ExtractedText.Should().Contain("Director of Engineering");
        result.ExtractedText.Should().Contain("leading multiple engineering teams");
    }

    [Fact]
    public void Html_main_content_is_used_when_json_ld_is_absent()
    {
        var extractor = new JobPageContentExtractor(new JobPageRetrievalOptions());
        var document = new WebPageDocument(
            new Uri("https://example.com/jobs/1"),
            "text/html",
            """
            <html>
              <head><title>Engineering Director</title></head>
              <body>
                <nav>Navigation</nav>
                <main>
                  <h1>Engineering Director</h1>
                  <p>Responsibilities</p>
                  <ul>
                    <li>Lead multiple teams</li>
                    <li>Own hiring and planning</li>
                  </ul>
                  <p>Qualifications</p>
                  <p>Experience with platform engineering and delivery.</p>
                </main>
                <footer>Footer</footer>
              </body>
            </html>
            """,
            null);

        var result = extractor.Extract(document);

        result.IsSuccessful.Should().BeTrue();
        result.Source.Should().Be(JobPageContentSource.HtmlMainContent);
        result.ExtractedText.Should().Contain("Engineering Director");
        result.ExtractedText.Should().Contain("- Lead multiple teams");
        result.ExtractedText.Should().NotContain("Navigation");
    }

    [Fact]
    public void Challenge_page_is_detected()
    {
        var extractor = new JobPageContentExtractor(new JobPageRetrievalOptions());
        var document = new WebPageDocument(
            new Uri("https://example.com/jobs/1"),
            "text/html",
            """
            <html>
              <head><title>Please wait</title></head>
              <body>
                <main>
                  <p>Verify you are human</p>
                  <p>Enable JavaScript and cookies to continue.</p>
                </main>
              </body>
            </html>
            """,
            null);

        var result = extractor.Extract(document);

        result.IsSuccessful.Should().BeFalse();
        result.FailureReason.Should().Be(JobPageContentFailureReason.ChallengePage);
    }

    [Fact]
    public void Invalid_json_ld_is_ignored_when_html_fallback_succeeds()
    {
        var extractor = new JobPageContentExtractor(new JobPageRetrievalOptions());
        var document = new WebPageDocument(
            new Uri("https://example.com/jobs/1"),
            "text/html",
            """
            <html>
              <head>
                <script type="application/ld+json">{ invalid json </script>
              </head>
              <body>
                <main>
                  <h1>Platform Director</h1>
                  <p>Responsibilities</p>
                  <p>Lead multiple teams with strong planning, hiring, communication, and delivery ownership.</p>
                  <p>Qualifications</p>
                  <p>Experience with product delivery and platform modernization.</p>
                </main>
              </body>
            </html>
            """,
            null);

        var result = extractor.Extract(document);

        result.IsSuccessful.Should().BeTrue();
        result.Warnings.Should().Contain(x => x.Code == JobPageContentWarningCode.MalformedJsonLdIgnored);
    }
}
