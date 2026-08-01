using System.Net;

namespace CareerIntelligence.Infrastructure.WebIngestion;

internal static class UrlSafetyGuards
{
    private static readonly HashSet<string> BlockedHosts = new(StringComparer.OrdinalIgnoreCase)
    {
        "localhost",
        "localhost.localdomain",
        "metadata.google.internal",
        "metadata",
        "169.254.169.254"
    };

    public static async Task<bool> IsAllowedDestinationAsync(
        Uri uri,
        IHostAddressResolver resolver,
        CancellationToken cancellationToken)
    {
        if (!string.Equals(uri.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase)
            && !string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (!string.IsNullOrWhiteSpace(uri.UserInfo))
        {
            return false;
        }

        if (BlockedHosts.Contains(uri.Host))
        {
            return false;
        }

        if (IPAddress.TryParse(uri.Host, out var parsedAddress))
        {
            return !IsBlockedAddress(parsedAddress);
        }

        if (IsMachineLocalHostName(uri.Host))
        {
            return false;
        }

        var addresses = await resolver.GetHostAddressesAsync(uri.Host, cancellationToken);
        if (addresses.Length == 0)
        {
            return false;
        }

        return addresses.All(address => !IsBlockedAddress(address));
    }

    public static bool IsBlockedAddress(IPAddress address)
    {
        if (IPAddress.IsLoopback(address))
        {
            return true;
        }

        if (address.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork)
        {
            var bytes = address.GetAddressBytes();
            return bytes[0] switch
            {
                0 => true,
                10 => true,
                127 => true,
                169 when bytes[1] == 254 => true,
                172 when bytes[1] is >= 16 and <= 31 => true,
                192 when bytes[1] == 168 => true,
                >= 224 and <= 239 => true,
                _ => false
            };
        }

        if (address.AddressFamily == System.Net.Sockets.AddressFamily.InterNetworkV6)
        {
            if (address.Equals(IPAddress.IPv6Loopback)
                || address.IsIPv6LinkLocal
                || address.IsIPv6Multicast
                || address.IsIPv6SiteLocal)
            {
                return true;
            }

            var bytes = address.GetAddressBytes();
            return bytes[0] switch
            {
                0xFC or 0xFD => true,
                0xFE when (bytes[1] & 0xC0) == 0x80 => true,
                _ => false
            };
        }

        return true;
    }

    private static bool IsMachineLocalHostName(string host)
        => !host.Contains('.')
            || host.EndsWith(".local", StringComparison.OrdinalIgnoreCase)
            || host.EndsWith(".internal", StringComparison.OrdinalIgnoreCase);
}
