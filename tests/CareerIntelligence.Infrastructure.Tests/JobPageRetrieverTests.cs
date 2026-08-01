using System.Net;
using System.Net.Http;
using CareerIntelligence.Application.Opportunities;
using CareerIntelligence.Infrastructure.WebIngestion;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;

namespace CareerIntelligence.Infrastructure.Tests;

public sealed class JobPageRetrieverTests
{
    [Fact]
    public async Task Successful_html_response_is_returned()
    {
        using var client = CreateClient(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("<html><head><title>Role</title></head><body><main>Lead multiple engineering teams and deliver platform improvements with strong collaboration, planning, and hiring responsibilities.</main></body></html>")
        });
        var retriever = CreateRetriever(client);

        var result = await retriever.RetrieveAsync(new Uri("https://example.com/jobs/1"), CancellationToken.None);

        result.Status.Should().Be(WebPageRetrievalStatus.Success);
        result.Document.Should().NotBeNull();
        result.Document!.Content.Should().Contain("Lead multiple engineering teams");
    }

    [Fact]
    public async Task Unsupported_content_type_is_rejected()
    {
        using var client = CreateClient(_ =>
        {
            var response = new HttpResponseMessage(HttpStatusCode.OK);
            response.Content = new StringContent("{\"ok\":true}");
            response.Content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("application/json");
            return response;
        });
        var retriever = CreateRetriever(client);

        var result = await retriever.RetrieveAsync(new Uri("https://example.com/jobs/1"), CancellationToken.None);

        result.Status.Should().Be(WebPageRetrievalStatus.UnsupportedContentType);
    }

    [Fact]
    public async Task Redirect_to_blocked_destination_is_rejected()
    {
        var first = true;
        using var client = CreateClient(_ =>
        {
            if (first)
            {
                first = false;
                return new HttpResponseMessage(HttpStatusCode.Redirect)
                {
                    Headers = { Location = new Uri("https://127.0.0.1/jobs/1") }
                };
            }

            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("should never happen")
            };
        });

        var retriever = new JobPageRetriever(
            client,
            new JobPageRetrievalOptions(),
            new MapResolver(new Dictionary<string, IPAddress[]>
            {
                ["example.com"] = [IPAddress.Parse("93.184.216.34")],
                ["127.0.0.1"] = [IPAddress.Loopback]
            }),
            NullLogger<JobPageRetriever>.Instance);

        var result = await retriever.RetrieveAsync(new Uri("https://example.com/jobs/1"), CancellationToken.None);

        result.Status.Should().Be(WebPageRetrievalStatus.BlockedDestination);
    }

    [Fact]
    public async Task Response_too_large_is_rejected()
    {
        var largeText = new string('x', 300);
        using var client = CreateClient(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(largeText)
        });
        var retriever = CreateRetriever(client, options: new JobPageRetrievalOptions { MaximumResponseBytes = 100, TimeoutSeconds = 15, MaximumRedirects = 5, MinimumExtractedTextLength = 100 });

        var result = await retriever.RetrieveAsync(new Uri("https://example.com/jobs/1"), CancellationToken.None);

        result.Status.Should().Be(WebPageRetrievalStatus.ResponseTooLarge);
    }

    [Fact]
    public async Task Not_found_is_mapped()
    {
        using var client = CreateClient(_ => new HttpResponseMessage(HttpStatusCode.NotFound));
        var retriever = CreateRetriever(client);

        var result = await retriever.RetrieveAsync(new Uri("https://example.com/jobs/1"), CancellationToken.None);

        result.Status.Should().Be(WebPageRetrievalStatus.NotFound);
    }

    private static JobPageRetriever CreateRetriever(HttpClient client, JobPageRetrievalOptions? options = null)
    {
        return new JobPageRetriever(
            client,
            options ?? new JobPageRetrievalOptions(),
            new MapResolver(new Dictionary<string, IPAddress[]>
            {
                ["example.com"] = [IPAddress.Parse("93.184.216.34")]
            }),
            NullLogger<JobPageRetriever>.Instance);
    }

    private static HttpClient CreateClient(Func<HttpRequestMessage, HttpResponseMessage> responder)
    {
        var handler = new DelegateHandler(responder);
        return new HttpClient(handler)
        {
            BaseAddress = new Uri("https://example.com")
        };
    }

    private sealed class DelegateHandler(Func<HttpRequestMessage, HttpResponseMessage> responder) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => Task.FromResult(responder(request));
    }

    private sealed class MapResolver(Dictionary<string, IPAddress[]> map) : IHostAddressResolver
    {
        public Task<IPAddress[]> GetHostAddressesAsync(string hostName, CancellationToken cancellationToken)
            => Task.FromResult(map.TryGetValue(hostName, out var addresses) ? addresses : [IPAddress.Parse("93.184.216.34")]);
    }
}
