using System.Net;

namespace CareerIntelligence.Infrastructure.WebIngestion;

internal interface IHostAddressResolver
{
    Task<IPAddress[]> GetHostAddressesAsync(string hostName, CancellationToken cancellationToken);
}
