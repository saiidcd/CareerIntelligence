using System.Net;
using CareerIntelligence.Infrastructure.WebIngestion;
using FluentAssertions;

namespace CareerIntelligence.Infrastructure.Tests;

public sealed class UrlSafetyGuardsTests
{
    [Fact]
    public async Task Public_https_destination_is_allowed()
    {
        var allowed = await UrlSafetyGuards.IsAllowedDestinationAsync(
            new Uri("https://example.com/jobs/1"),
            new FakeResolver(IPAddress.Parse("93.184.216.34")),
            CancellationToken.None);

        allowed.Should().BeTrue();
    }

    [Fact]
    public async Task Unsupported_scheme_is_rejected()
    {
        var allowed = await UrlSafetyGuards.IsAllowedDestinationAsync(
            new Uri("ftp://example.com/jobs/1"),
            new FakeResolver(IPAddress.Parse("93.184.216.34")),
            CancellationToken.None);

        allowed.Should().BeFalse();
    }

    [Fact]
    public async Task Localhost_is_rejected()
    {
        var allowed = await UrlSafetyGuards.IsAllowedDestinationAsync(
            new Uri("https://localhost/jobs/1"),
            new FakeResolver(IPAddress.Loopback),
            CancellationToken.None);

        allowed.Should().BeFalse();
    }

    [Fact]
    public async Task Private_ipv4_is_rejected()
    {
        var allowed = await UrlSafetyGuards.IsAllowedDestinationAsync(
            new Uri("https://example.internal/jobs/1"),
            new FakeResolver(IPAddress.Parse("10.0.0.25")),
            CancellationToken.None);

        allowed.Should().BeFalse();
    }

    [Fact]
    public async Task IPv6_loopback_is_rejected()
    {
        var allowed = await UrlSafetyGuards.IsAllowedDestinationAsync(
            new Uri("https://example.com/jobs/1"),
            new FakeResolver(IPAddress.IPv6Loopback),
            CancellationToken.None);

        allowed.Should().BeFalse();
    }

    private sealed class FakeResolver(params IPAddress[] addresses) : IHostAddressResolver
    {
        public Task<IPAddress[]> GetHostAddressesAsync(string hostName, CancellationToken cancellationToken)
            => Task.FromResult(addresses);
    }
}
