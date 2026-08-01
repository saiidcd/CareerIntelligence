using System.Net;

namespace CareerIntelligence.Infrastructure.WebIngestion;

internal sealed class SystemHostAddressResolver : IHostAddressResolver
{
    public Task<IPAddress[]> GetHostAddressesAsync(string hostName, CancellationToken cancellationToken)
        => Dns.GetHostAddressesAsync(hostName, cancellationToken);
}
