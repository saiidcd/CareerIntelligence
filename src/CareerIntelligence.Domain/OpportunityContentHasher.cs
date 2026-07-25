using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace CareerIntelligence.Domain;

public static partial class OpportunityContentHasher
{
    public static string ComputeHash(string companyName, string title, string rawPostingText)
    {
        var normalized = string.Join("|", Normalize(companyName), Normalize(title), Normalize(rawPostingText));
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(normalized));
        return Convert.ToHexString(bytes);
    }

    public static string Normalize(string? value)
    {
        var input = value?.Trim() ?? string.Empty;
        input = input.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n');
        input = RepeatedWhitespace().Replace(input, " ");
        return input.Trim().ToLowerInvariant();
    }

    [GeneratedRegex(@"\s+", RegexOptions.Compiled)]
    private static partial Regex RepeatedWhitespace();
}
