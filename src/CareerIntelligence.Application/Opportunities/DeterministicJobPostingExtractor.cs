using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using CareerIntelligence.Domain;

namespace CareerIntelligence.Application.Opportunities;

public sealed partial class DeterministicJobPostingExtractor : IDeterministicJobPostingExtractionProvider
{
    public string ProviderName => "Deterministic";

    private static readonly string[] ResponsibilityHeadings =
    [
        "responsibilities",
        "what you'll do",
        "what you’ll do",
        "the role",
        "your impact",
        "what you will do",
        "key responsibilities",
        "in this role"
    ];

    private static readonly string[] RequiredHeadings =
    [
        "requirements",
        "required qualifications",
        "what you bring",
        "what we're looking for",
        "what we are looking for",
        "qualifications",
        "minimum qualifications",
        "about you"
    ];

    private static readonly string[] PreferredHeadings =
    [
        "preferred qualifications",
        "nice to have",
        "nice-to-have",
        "bonus",
        "bonus points",
        "additional qualifications",
        "assets"
    ];

    public Task<JobPostingExtractionOutcome> ExtractAsync(
        JobPostingExtractionRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();

        var result = ExtractCore(request.RawPostingText).FilterToRequestedFields(request.RequestedFields);
        return Task.FromResult(new JobPostingExtractionOutcome(result, false, false, []));
    }

    public JobPostingExtractionResult Extract(string rawPostingText) => ExtractCore(rawPostingText);

    internal JobPostingExtractionResult ExtractCore(string rawPostingText)
    {
        var normalized = NormalizeForAnalysis(rawPostingText);
        var lines = normalized.Split('\n');
        var sections = ParseSections(lines);

        return new JobPostingExtractionResult(
            ExtractCompany(lines, normalized),
            ExtractTitle(lines),
            ExtractLocation(lines, normalized),
            ExtractWorkArrangement(normalized),
            ExtractRemotePolicy(normalized),
            ExtractCompensation(normalized),
            ExtractSection(sections, ResponsibilityHeadings),
            ExtractSection(sections, RequiredHeadings),
            ExtractSection(sections, PreferredHeadings));
    }

    private static string NormalizeForAnalysis(string rawPostingText)
    {
        var normalized = rawPostingText.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n');
        var lines = normalized.Split('\n')
            .Select(line => line.TrimEnd())
            .ToList();

        var builder = new StringBuilder();
        var blankCount = 0;
        foreach (var line in lines)
        {
            if (string.IsNullOrWhiteSpace(line))
            {
                blankCount++;
                if (blankCount > 1)
                {
                    continue;
                }
            }
            else
            {
                blankCount = 0;
            }

            if (builder.Length > 0)
            {
                builder.Append('\n');
            }

            builder.Append(line);
        }

        return NormalizeTypography(builder.ToString());
    }

    private static string NormalizeTypography(string value)
        => value
            .Replace('\u2019', '\'')
            .Replace('\u2018', '\'')
            .Replace('\u2013', '-')
            .Replace('\u2014', '-')
            .Replace('\u00a0', ' ');

    private static Dictionary<string, string> ParseSections(string[] lines)
    {
        var sections = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        string? currentHeading = null;
        var current = new StringBuilder();

        foreach (var rawLine in lines)
        {
            var line = rawLine.Trim();
            if (TryRecognizeHeading(line, out var heading))
            {
                if (currentHeading is not null)
                {
                    sections[currentHeading] = current.ToString().Trim();
                }

                currentHeading = heading;
                current.Clear();
                continue;
            }

            if (currentHeading is null)
            {
                continue;
            }

            if (current.Length > 0)
            {
                current.Append('\n');
            }

            current.Append(rawLine);
        }

        if (currentHeading is not null)
        {
            sections[currentHeading] = current.ToString().Trim();
        }

        return sections;
    }

    private static bool TryRecognizeHeading(string line, out string heading)
    {
        heading = string.Empty;
        if (string.IsNullOrWhiteSpace(line) || line.Length > 60)
        {
            return false;
        }

        var normalized = NormalizeHeading(line);
        if (ResponsibilityHeadings.Contains(normalized, StringComparer.OrdinalIgnoreCase)
            || RequiredHeadings.Contains(normalized, StringComparer.OrdinalIgnoreCase)
            || PreferredHeadings.Contains(normalized, StringComparer.OrdinalIgnoreCase))
        {
            heading = normalized;
            return true;
        }

        return false;
    }

    private static string NormalizeHeading(string line)
        => line.Trim().Trim(':').Replace("’", "'", StringComparison.Ordinal).ToLowerInvariant();

    private static ExtractedField<string> ExtractSection(IReadOnlyDictionary<string, string> sections, IEnumerable<string> headings)
    {
        foreach (var heading in headings)
        {
            if (!sections.TryGetValue(heading, out var text) || string.IsNullOrWhiteSpace(text))
            {
                continue;
            }

            return new ExtractedField<string>(text.Trim(), ExtractionConfidence.High, ExtractionSource.Deterministic, BoundEvidence(text));
        }

        return new ExtractedField<string>(null, ExtractionConfidence.None, ExtractionSource.None, null);
    }

    private static ExtractedField<string> ExtractCompany(string[] lines, string normalized)
    {
        foreach (var line in lines.Take(8))
        {
            var match = CompanyLabelRegex().Match(line);
            if (match.Success)
            {
                return new ExtractedField<string>(match.Groups["value"].Value.Trim(), ExtractionConfidence.High, ExtractionSource.Deterministic, BoundEvidence(line));
            }
        }

        var atMatch = AtCompanyRegex().Match(normalized);
        if (atMatch.Success)
        {
            return new ExtractedField<string>(atMatch.Groups["company"].Value.Trim().TrimEnd(','), ExtractionConfidence.Medium, ExtractionSource.Deterministic, BoundEvidence(atMatch.Value));
        }

        foreach (var line in lines.Take(5))
        {
            if (line.Length is > 2 and < 50
                && !LooksLikeHeading(line)
                && !LooksLikeJobTitle(line)
                && !LooksLikeTitleSentence(line)
                && !PlatformNames.Contains(line.Trim(), StringComparer.OrdinalIgnoreCase))
            {
                return new ExtractedField<string>(line.Trim(), ExtractionConfidence.Low, ExtractionSource.Deterministic, BoundEvidence(line));
            }
        }

        return new ExtractedField<string>(null, ExtractionConfidence.None, ExtractionSource.None, null);
    }

    private static ExtractedField<string> ExtractTitle(string[] lines)
    {
        foreach (var line in lines.Take(8))
        {
            var labelMatch = TitleLabelRegex().Match(line);
            if (labelMatch.Success)
            {
                return new ExtractedField<string>(labelMatch.Groups["value"].Value.Trim(), ExtractionConfidence.High, ExtractionSource.Deterministic, BoundEvidence(line));
            }
        }

        var headerLines = new List<string>();
        foreach (var line in lines)
        {
            if (string.IsNullOrWhiteSpace(line))
            {
                if (headerLines.Count > 0)
                {
                    break;
                }

                continue;
            }

            headerLines.Add(line);
            if (headerLines.Count >= 4)
            {
                break;
            }
        }

        foreach (var line in headerLines)
        {
            var trimmed = line.Trim();
            if (trimmed.Length is < 4 or > 90
                || LooksLikeHeading(trimmed)
                || trimmed.Contains("remote", StringComparison.OrdinalIgnoreCase)
                || trimmed.Contains("hybrid", StringComparison.OrdinalIgnoreCase)
                || !LooksLikeJobTitle(trimmed))
            {
                continue;
            }

            return new ExtractedField<string>(trimmed, ExtractionConfidence.Medium, ExtractionSource.Deterministic, BoundEvidence(trimmed));
        }

        return new ExtractedField<string>(null, ExtractionConfidence.None, ExtractionSource.None, null);
    }

    private static ExtractedField<string> ExtractLocation(string[] lines, string normalized)
    {
        foreach (var line in lines.Take(10))
        {
            var labelMatch = LocationLabelRegex().Match(line);
            if (labelMatch.Success)
            {
                return new ExtractedField<string>(labelMatch.Groups["value"].Value.Trim(), ExtractionConfidence.High, ExtractionSource.Deterministic, BoundEvidence(line));
            }
        }

        var remoteCountryMatch = RemoteCountryRegex().Match(normalized);
        if (remoteCountryMatch.Success)
        {
            return new ExtractedField<string>(remoteCountryMatch.Value.Trim(), ExtractionConfidence.Medium, ExtractionSource.Deterministic, BoundEvidence(remoteCountryMatch.Value));
        }

        foreach (var line in lines.Take(12))
        {
            var cityProvinceMatch = CityProvinceRegex().Match(line);
            if (cityProvinceMatch.Success)
            {
                return new ExtractedField<string>(cityProvinceMatch.Value.Trim(), ExtractionConfidence.Medium, ExtractionSource.Deterministic, BoundEvidence(line));
            }
        }

        return new ExtractedField<string>(null, ExtractionConfidence.None, ExtractionSource.None, null);
    }

    private static ExtractedField<WorkArrangement> ExtractWorkArrangement(string normalized)
    {
        var remote = FindFirstMatch(normalized, RemoteArrangementRegex());
        var hybrid = FindFirstMatch(normalized, HybridArrangementRegex());
        var onsite = FindFirstMatch(normalized, OnSiteArrangementRegex());

        var matches = new List<(WorkArrangement Arrangement, string Evidence)>
        {
            remote is null ? default : (WorkArrangement.Remote, remote),
            hybrid is null ? default : (WorkArrangement.Hybrid, hybrid),
            onsite is null ? default : (WorkArrangement.OnSite, onsite)
        }.Where(x => !string.IsNullOrWhiteSpace(x.Evidence)).ToList();

        if (matches.Count == 0)
        {
            return new ExtractedField<WorkArrangement>(WorkArrangement.Unknown, ExtractionConfidence.None, ExtractionSource.None, null);
        }

        if (matches.Select(x => x.Arrangement).Distinct().Count() > 1)
        {
            return new ExtractedField<WorkArrangement>(WorkArrangement.Unknown, ExtractionConfidence.Low, ExtractionSource.Deterministic, BoundEvidence(matches[0].Evidence));
        }

        var match = matches[0];
        var confidence = match.Arrangement switch
        {
            WorkArrangement.Hybrid or WorkArrangement.OnSite => ExtractionConfidence.High,
            _ => match.Evidence.Contains("remote collaboration", StringComparison.OrdinalIgnoreCase)
                ? ExtractionConfidence.None
                : ExtractionConfidence.Medium
        };

        return confidence == ExtractionConfidence.None
            ? new ExtractedField<WorkArrangement>(WorkArrangement.Unknown, ExtractionConfidence.None, ExtractionSource.None, null)
            : new ExtractedField<WorkArrangement>(match.Arrangement, confidence, ExtractionSource.Deterministic, BoundEvidence(match.Evidence));
    }

    private static ExtractedField<string> ExtractRemotePolicy(string normalized)
    {
        var match = RemotePolicyRegex().Match(normalized);
        if (!match.Success)
        {
            return new ExtractedField<string>(null, ExtractionConfidence.None, ExtractionSource.None, null);
        }

        var value = match.Value.Trim();
        return new ExtractedField<string>(value, ExtractionConfidence.Medium, ExtractionSource.Deterministic, BoundEvidence(value));
    }

    private static ExtractedCompensation ExtractCompensation(string normalized)
    {
        var match = CompensationRegex().Matches(normalized)
            .Select(m => new
            {
                Match = m,
                Context = ExpandContext(normalized, m.Index, m.Length),
                BroaderContext = ExpandContext(normalized, m.Index, m.Length, 120),
                Score = ScoreCompensationMatch(ExpandContext(normalized, m.Index, m.Length, 120))
            })
            .Where(x => x.Score > 0)
            .OrderByDescending(x => x.Score)
            .Select(x => new { x.Match, x.Context, x.BroaderContext })
            .FirstOrDefault();

        if (match is null || !match.Match.Success)
        {
            return new ExtractedCompensation(null, null, null, null, ExtractionConfidence.None, ExtractionSource.None, null);
        }

        var evidence = BoundEvidence(match.Context);
        var currency = DetectCurrency(match.Match, match.Context, match.BroaderContext, normalized);
        var minimum = ParseAmount(match.Match.Groups["min"].Value, match.Match.Groups["minsuffix"].Value);
        var maximum = match.Match.Groups["max"].Success ? ParseAmount(match.Match.Groups["max"].Value, match.Match.Groups["maxsuffix"].Value) : null;

        if (string.IsNullOrWhiteSpace(currency))
        {
            return new ExtractedCompensation(match.Match.Value.Trim(), minimum, maximum, null, ExtractionConfidence.Low, ExtractionSource.Deterministic, evidence);
        }

        return new ExtractedCompensation(match.Match.Value.Trim(), minimum, maximum, currency, ExtractionConfidence.High, ExtractionSource.Deterministic, evidence);
    }

    private static int ScoreCompensationMatch(string text)
    {
        var lower = text.ToLowerInvariant();
        if (lower.Contains("hour", StringComparison.Ordinal)
            || lower.Contains("/hr", StringComparison.Ordinal)
            || lower.Contains('%')
            || ExperienceRegex().IsMatch(lower))
        {
            return 0;
        }

        var score = 1;
        if (lower.Contains("base salary", StringComparison.Ordinal)
            || lower.Contains("annual salary", StringComparison.Ordinal)
            || lower.Contains("pay range", StringComparison.Ordinal)
            || lower.Contains("compensation", StringComparison.Ordinal))
        {
            score += 2;
        }

        if (lower.Contains("cad", StringComparison.Ordinal) || lower.Contains("usd", StringComparison.Ordinal))
        {
            score += 2;
        }

        return score;
    }

    private static string ExpandContext(string source, int index, int length, int padding = 30)
    {
        var start = Math.Max(0, index - padding);
        var end = Math.Min(source.Length, index + length + padding);
        return source[start..end];
    }

    private static string? DetectCurrency(Match match, string context, string broaderContext, string normalized)
    {
        var currency = NormalizeCurrency(match, context);
        if (!string.IsNullOrWhiteSpace(currency))
        {
            return currency;
        }

        currency = DetectCurrencyToken(match.Value);
        if (!string.IsNullOrWhiteSpace(currency))
        {
            return currency;
        }

        currency = DetectCurrencyToken(context);
        if (!string.IsNullOrWhiteSpace(currency))
        {
            return currency;
        }

        currency = DetectCurrencyToken(broaderContext);
        if (!string.IsNullOrWhiteSpace(currency))
        {
            return currency;
        }

        return DetectCurrencyToken(normalized);
    }

    private static string? NormalizeCurrency(Match match, string context)
    {
        var raw = match.Groups["currency"].Success && !string.IsNullOrWhiteSpace(match.Groups["currency"].Value)
            ? match.Groups["currency"].Value
            : match.Groups["currencytail"].Value;
        if (string.IsNullOrWhiteSpace(raw))
        {
            raw = context.Contains("cad", StringComparison.OrdinalIgnoreCase)
                ? "CAD"
                : context.Contains("usd", StringComparison.OrdinalIgnoreCase)
                    ? "USD"
                    : string.Empty;
        }

        if (string.IsNullOrWhiteSpace(raw))
        {
            return null;
        }

        var normalized = raw.Trim().ToUpperInvariant();
        return normalized switch
        {
            "CAD" => "CAD",
            "USD" => "USD",
            "CANADIAN DOLLARS" => "CAD",
            "US DOLLARS" => "USD",
            _ => null
        };
    }

    private static string? DetectCurrencyToken(string value)
    {
        if (value.Contains("cad", StringComparison.OrdinalIgnoreCase)
            || value.Contains("canadian dollars", StringComparison.OrdinalIgnoreCase))
        {
            return "CAD";
        }

        if (value.Contains("usd", StringComparison.OrdinalIgnoreCase)
            || value.Contains("us dollars", StringComparison.OrdinalIgnoreCase))
        {
            return "USD";
        }

        return null;
    }

    private static decimal? ParseAmount(string amount, string suffix)
    {
        if (string.IsNullOrWhiteSpace(amount))
        {
            return null;
        }

        var cleaned = amount.Replace(",", string.Empty, StringComparison.Ordinal);
        if (!decimal.TryParse(cleaned, NumberStyles.Number, CultureInfo.InvariantCulture, out var value))
        {
            return null;
        }

        if (suffix.Contains('k', StringComparison.OrdinalIgnoreCase))
        {
            value *= 1000;
        }

        return decimal.Truncate(value);
    }

    private static bool LooksLikeHeading(string value)
        => TryRecognizeHeading(value, out _)
            || value.Equals("about the role", StringComparison.OrdinalIgnoreCase)
            || value.Equals("job description", StringComparison.OrdinalIgnoreCase);

    private static bool LooksLikeTitleSentence(string value)
        => value.Length > 60 || value.Contains('.') || value.Contains("click", StringComparison.OrdinalIgnoreCase);

    private static bool LooksLikeJobTitle(string value)
        => JobTitleRegex().IsMatch(value)
            && !value.Equals("about the role", StringComparison.OrdinalIgnoreCase)
            && !value.Equals("job description", StringComparison.OrdinalIgnoreCase);

    private static string? FindFirstMatch(string value, Regex regex)
    {
        var match = regex.Match(value);
        return match.Success ? match.Value : null;
    }

    private static string? BoundEvidence(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var trimmed = value.Trim();
        return trimmed.Length <= 180 ? trimmed : trimmed[..180];
    }

    private static readonly string[] PlatformNames = ["LinkedIn", "Greenhouse", "Lever"];

    [GeneratedRegex(@"^\s*company\s*:\s*(?<value>.+)$", RegexOptions.IgnoreCase | RegexOptions.Compiled | RegexOptions.Multiline)]
    private static partial Regex CompanyLabelRegex();

    [GeneratedRegex(@"\bat\s+(?<company>[A-Z][A-Za-z0-9&,'\-. ]{1,50})\s*,?\s+we\b", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
    private static partial Regex AtCompanyRegex();

    [GeneratedRegex(@"^\s*(job\s*title|position|role)\s*:\s*(?<value>.+)$", RegexOptions.IgnoreCase | RegexOptions.Compiled | RegexOptions.Multiline)]
    private static partial Regex TitleLabelRegex();

    [GeneratedRegex(@"\b(director|manager|head|vice president|vp|engineer|architect|developer|lead|principal|staff)\b", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
    private static partial Regex JobTitleRegex();

    [GeneratedRegex(@"^\s*location\s*:\s*(?<value>.+)$", RegexOptions.IgnoreCase | RegexOptions.Compiled | RegexOptions.Multiline)]
    private static partial Regex LocationLabelRegex();

    [GeneratedRegex(@"\bremote\s+(within|across|anywhere in)\s+(canada|ontario|alberta|british columbia|united states|usa)\b", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
    private static partial Regex RemoteCountryRegex();

    [GeneratedRegex(@"\b[A-Z][a-z]+(?:\s+[A-Z][a-z]+)?\s*,\s*(ON|Ontario|BC|British Columbia|AB|Alberta|CA|Canada|USA|United States)\b", RegexOptions.Compiled)]
    private static partial Regex CityProvinceRegex();

    [GeneratedRegex(@"\b(fully remote|remote position|remote role|work from home|distributed team|remote within canada|canada remote|remote anywhere in canada)\b", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
    private static partial Regex RemoteArrangementRegex();

    [GeneratedRegex(@"\b(hybrid|days per week in office|in-office days|combination of remote and office work)\b", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
    private static partial Regex HybridArrangementRegex();

    [GeneratedRegex(@"\b(on-site|onsite|in office five days|office-based|must work from the office)\b", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
    private static partial Regex OnSiteArrangementRegex();

    [GeneratedRegex(@"([^.]*\b(remote|hybrid|onsite|on-site|in office|office attendance|time zone|province|country)\b[^.]*)", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
    private static partial Regex RemotePolicyRegex();

    [GeneratedRegex(@"(?<label>base salary|annual salary|compensation|pay range)?[^\n]{0,30}?(?<currency>CAD|USD|Canadian dollars|US dollars)?\s*\$?\s*(?<min>\d{2,3}(?:,\d{3})+|\d{2,3})(?<minsuffix>k)?\s*(?:-|to|–|—|up to|starting at)?\s*\$?\s*(?<max>\d{2,3}(?:,\d{3})+|\d{2,3})?\s*(?<maxsuffix>k)?\s*(?<currencytail>CAD|USD|Canadian dollars|US dollars)?", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
    private static partial Regex CompensationRegex();

    [GeneratedRegex(@"\b\d+\+?\s+years?\b", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
    private static partial Regex ExperienceRegex();
}
