using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using CareerIntelligence.Domain;

namespace CareerIntelligence.Application.Opportunities;

public sealed partial class DeterministicJobPostingExtractor : IDeterministicJobPostingExtractionProvider
{
    private const decimal MinimumAnnualCompensation = 20000;
    private const decimal MaximumAnnualCompensation = 2000000;

    private static readonly string[] ResponsibilityHeadings =
    [
        "responsibilities",
        "what you'll do",
        "what youâ€™ll do",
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
        "about you",
        "in order to be successful, you must bring",
        "to be successful, you must bring",
        "to be successful, you will bring",
        "to be successful in this role, you will need",
        "what you must bring",
        "you must bring",
        "you will bring",
        "what success requires",
        "the successful candidate will have",
        "to succeed in this role",
        "what you'll need",
        "what youâ€™ll need",
        "what you need"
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

    private static readonly string[] SectionBoundaryHeadings =
    [
        "expected salary ranges",
        "expected salary range",
        "compensation",
        "benefits"
    ];

    private static readonly string[] CompensationContextSignals =
    [
        "salary",
        "base salary",
        "expected salary range",
        "expected salary ranges",
        "pay range",
        "compensation",
        "annual pay",
        "annual salary",
        "expected range for the role"
    ];

    private static readonly string[] CompensationRejectSignals =
    [
        "days ago",
        "applicants",
        "views",
        "followers",
        "connections",
        "people clicked apply",
        "bonus percentage",
        "equity percentage"
    ];

    private static readonly string[] RemotePolicySignals =
    [
        "remote",
        "hybrid",
        "on-site",
        "onsite",
        "office",
        "work from home",
        "distributed",
        "days per week",
        "location requirement",
        "eligible locations",
        "province",
        "country",
        "time zone"
    ];

    private static readonly string[] PlatformNames = ["LinkedIn", "Greenhouse", "Lever"];

    public string ProviderName => "Deterministic";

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
            ExtractEmploymentType(normalized),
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
            .Select(line => NormalizeTypography(line.TrimEnd()))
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

        return builder.ToString();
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
        if (string.IsNullOrWhiteSpace(line) || line.Length > 90)
        {
            return false;
        }

        var normalized = NormalizeHeading(line);
        if (ResponsibilityHeadings.Contains(normalized, StringComparer.OrdinalIgnoreCase)
            || RequiredHeadings.Contains(normalized, StringComparer.OrdinalIgnoreCase)
            || PreferredHeadings.Contains(normalized, StringComparer.OrdinalIgnoreCase)
            || SectionBoundaryHeadings.Contains(normalized, StringComparer.OrdinalIgnoreCase))
        {
            heading = normalized;
            return true;
        }

        return false;
    }

    private static string NormalizeHeading(string line)
        => line.Trim().Trim(':').Replace("â€™", "'", StringComparison.Ordinal).ToLowerInvariant();

    private static ExtractedField<string> ExtractSection(IReadOnlyDictionary<string, string> sections, IEnumerable<string> headings)
    {
        foreach (var heading in headings)
        {
            if (!sections.TryGetValue(heading, out var text) || string.IsNullOrWhiteSpace(text))
            {
                continue;
            }

            var cleaned = text.Trim();
            if (cleaned.Length < 20 || LooksLikeUiChrome(cleaned))
            {
                continue;
            }

            return new ExtractedField<string>(cleaned, ExtractionConfidence.High, ExtractionSource.Deterministic, BoundEvidence(cleaned));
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
                var candidate = match.Groups["value"].Value.Trim();
                if (IsValidCompanyCandidate(candidate))
                {
                    return new ExtractedField<string>(candidate, ExtractionConfidence.High, ExtractionSource.Deterministic, BoundEvidence(line));
                }
            }
        }

        var atMatch = AtCompanyRegex().Match(normalized);
        if (atMatch.Success)
        {
            var candidate = atMatch.Groups["company"].Value.Trim().TrimEnd(',');
            if (IsValidCompanyCandidate(candidate))
            {
                return new ExtractedField<string>(candidate, ExtractionConfidence.Medium, ExtractionSource.Deterministic, BoundEvidence(atMatch.Value));
            }
        }

        foreach (var line in lines.Take(8))
        {
            var candidate = line.Trim();
            if (candidate.Length is > 2 and <= 80
                && IsValidCompanyCandidate(candidate)
                && !LooksLikeHeading(candidate)
                && !LooksLikeJobTitle(candidate))
            {
                return new ExtractedField<string>(candidate, ExtractionConfidence.Low, ExtractionSource.Deterministic, BoundEvidence(candidate));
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
            if (trimmed.Length is < 4 or > 110
                || trimmed.Equals("about the role", StringComparison.OrdinalIgnoreCase)
                || trimmed.Equals("job description", StringComparison.OrdinalIgnoreCase)
                || LooksLikeHeading(trimmed)
                || trimmed.Contains("remote", StringComparison.OrdinalIgnoreCase)
                || trimmed.Contains("hybrid", StringComparison.OrdinalIgnoreCase)
                || trimmed.Contains("full-time", StringComparison.OrdinalIgnoreCase)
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
                var candidate = labelMatch.Groups["value"].Value.Trim();
                if (IsValidLocationCandidate(candidate))
                {
                    return new ExtractedField<string>(candidate, ExtractionConfidence.High, ExtractionSource.Deterministic, BoundEvidence(line));
                }
            }
        }

        var remoteCountryMatch = RemoteCountryRegex().Match(normalized);
        if (remoteCountryMatch.Success && IsValidLocationCandidate(remoteCountryMatch.Value.Trim()))
        {
            return new ExtractedField<string>(remoteCountryMatch.Value.Trim(), ExtractionConfidence.Medium, ExtractionSource.Deterministic, BoundEvidence(remoteCountryMatch.Value));
        }

        foreach (var line in lines.Take(12))
        {
            var cityProvinceMatch = CityProvinceRegex().Match(line);
            if (cityProvinceMatch.Success)
            {
                var candidate = cityProvinceMatch.Value.Trim();
                if (IsValidLocationCandidate(candidate))
                {
                    return new ExtractedField<string>(candidate, ExtractionConfidence.Medium, ExtractionSource.Deterministic, BoundEvidence(line));
                }
            }
        }

        return new ExtractedField<string>(null, ExtractionConfidence.None, ExtractionSource.None, null);
    }

    private static ExtractedField<WorkArrangement> ExtractWorkArrangement(string normalized)
    {
        if (normalized.Contains("remote collaboration", StringComparison.OrdinalIgnoreCase))
        {
            return new ExtractedField<WorkArrangement>(WorkArrangement.Unknown, ExtractionConfidence.None, ExtractionSource.None, null);
        }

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

    private static ExtractedField<EmploymentType> ExtractEmploymentType(string normalized)
    {
        var match = EmploymentTypeRegex().Match(normalized);
        if (!match.Success)
        {
            return new ExtractedField<EmploymentType>(EmploymentType.Unknown, ExtractionConfidence.None, ExtractionSource.None, null);
        }

        var employmentType = match.Value.ToLowerInvariant() switch
        {
            "full-time" or "full time" => EmploymentType.FullTime,
            "part-time" or "part time" => EmploymentType.PartTime,
            "contract" => EmploymentType.Contract,
            "temporary" or "temp" => EmploymentType.Temporary,
            "internship" or "intern" => EmploymentType.Internship,
            _ => EmploymentType.Other
        };

        return new ExtractedField<EmploymentType>(employmentType, ExtractionConfidence.High, ExtractionSource.Deterministic, BoundEvidence(match.Value));
    }

    private static ExtractedField<string> ExtractRemotePolicy(string normalized)
    {
        var match = RemotePolicyRegex().Match(normalized);
        if (!match.Success)
        {
            return new ExtractedField<string>(null, ExtractionConfidence.None, ExtractionSource.None, null);
        }

        var value = match.Value.Trim();
        if (!RemotePolicySignals.Any(signal => value.Contains(signal, StringComparison.OrdinalIgnoreCase))
            || LooksLikeUiChrome(value))
        {
            return new ExtractedField<string>(null, ExtractionConfidence.None, ExtractionSource.None, null);
        }

        return new ExtractedField<string>(value, ExtractionConfidence.Medium, ExtractionSource.Deterministic, BoundEvidence(value));
    }

    private static ExtractedCompensation ExtractCompensation(string normalized)
    {
        CompensationCandidate? best = null;
        var lines = normalized.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        for (var index = 0; index < lines.Length; index++)
        {
            var line = lines[index];
            var combined = index + 1 < lines.Length ? $"{line} {lines[index + 1]}".Trim() : line;

            foreach (var candidateText in new[] { line, combined })
            {
                var candidate = TryCreateCompensationCandidate(candidateText);
                if (candidate is null)
                {
                    continue;
                }

                if (best is null || candidate.Score > best.Score)
                {
                    best = candidate;
                }
            }
        }

        if (best is null)
        {
            return new ExtractedCompensation(
                new ExtractedField<string>(null, ExtractionConfidence.None, ExtractionSource.None, null),
                new ExtractedField<decimal>(default, ExtractionConfidence.None, ExtractionSource.None, null),
                new ExtractedField<decimal>(default, ExtractionConfidence.None, ExtractionSource.None, null),
                new ExtractedField<string>(null, ExtractionConfidence.None, ExtractionSource.None, null));
        }

        return new ExtractedCompensation(
            new ExtractedField<string>(best.Text, ExtractionConfidence.High, ExtractionSource.Deterministic, best.Evidence),
            new ExtractedField<decimal>(best.Minimum, ExtractionConfidence.High, ExtractionSource.Deterministic, best.Evidence),
            new ExtractedField<decimal>(best.Maximum, ExtractionConfidence.High, ExtractionSource.Deterministic, best.Evidence),
            new ExtractedField<string>(best.Currency, best.CurrencyConfidence, best.CurrencyConfidence == ExtractionConfidence.None ? ExtractionSource.None : ExtractionSource.Deterministic, best.CurrencyEvidence));
    }

    private static CompensationCandidate? TryCreateCompensationCandidate(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        var lowered = text.ToLowerInvariant();
        if (!CompensationContextSignals.Any(signal => lowered.Contains(signal, StringComparison.OrdinalIgnoreCase))
            || CompensationRejectSignals.Any(signal => lowered.Contains(signal, StringComparison.OrdinalIgnoreCase))
            || lowered.Contains("hour", StringComparison.Ordinal)
            || lowered.Contains("/hr", StringComparison.Ordinal)
            || lowered.Contains('%')
            || ExperienceRegex().IsMatch(lowered))
        {
            return null;
        }

        var match = CompensationRegex().Match(text);
        if (!match.Success)
        {
            return null;
        }

        var minimum = ParseAmount(match.Groups["min"].Value, match.Groups["minsuffix"].Value);
        var maximum = ParseAmount(match.Groups["max"].Value, match.Groups["maxsuffix"].Value);
        if (!minimum.HasValue
            || !maximum.HasValue
            || minimum.Value < MinimumAnnualCompensation
            || maximum.Value > MaximumAnnualCompensation
            || maximum.Value < minimum.Value)
        {
            return null;
        }

        var currency = DetectCurrency(match, text, text, text);
        var currencyConfidence = ExtractionConfidence.High;
        var currencyEvidence = BoundEvidence(text);

        if (string.IsNullOrWhiteSpace(currency))
        {
            if (text.Contains("ontario", StringComparison.OrdinalIgnoreCase)
                && text.Contains("british columbia", StringComparison.OrdinalIgnoreCase))
            {
                currency = "CAD";
                currencyConfidence = ExtractionConfidence.Medium;
            }
            else
            {
                currencyConfidence = ExtractionConfidence.None;
            }
        }

        return new CompensationCandidate(
            match.Value.Trim(),
            minimum.Value,
            maximum.Value,
            currency,
            currencyConfidence,
            BoundEvidence(text),
            currencyEvidence,
            ScoreCompensationCandidate(text, currencyConfidence));
    }

    private static int ScoreCompensationCandidate(string text, ExtractionConfidence currencyConfidence)
    {
        var score = 1;
        if (CompensationContextSignals.Any(signal => text.Contains(signal, StringComparison.OrdinalIgnoreCase)))
        {
            score += 3;
        }

        if (currencyConfidence >= ExtractionConfidence.Medium)
        {
            score += 1;
        }

        return score;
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
            raw = context.Contains("cad", StringComparison.OrdinalIgnoreCase) || context.Contains("ca$", StringComparison.OrdinalIgnoreCase)
                ? "CAD"
                : context.Contains("usd", StringComparison.OrdinalIgnoreCase) || context.Contains("us$", StringComparison.OrdinalIgnoreCase)
                    ? "USD"
                    : string.Empty;
        }

        if (string.IsNullOrWhiteSpace(raw))
        {
            return null;
        }

        return raw.Trim().ToUpperInvariant() switch
        {
            "CAD" or "CA$" or "CANADIAN DOLLARS" => "CAD",
            "USD" or "US$" or "US DOLLARS" => "USD",
            _ => null
        };
    }

    private static string? DetectCurrencyToken(string value)
    {
        if (value.Contains("cad", StringComparison.OrdinalIgnoreCase)
            || value.Contains("ca$", StringComparison.OrdinalIgnoreCase)
            || value.Contains("canadian dollars", StringComparison.OrdinalIgnoreCase))
        {
            return "CAD";
        }

        if (value.Contains("usd", StringComparison.OrdinalIgnoreCase)
            || value.Contains("us$", StringComparison.OrdinalIgnoreCase)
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

    private static bool IsValidCompanyCandidate(string candidate)
        => candidate.Length is >= 2 and <= 100
            && !LooksLikeUiChrome(candidate)
            && !CityProvinceRegex().IsMatch(candidate)
            && !candidate.Contains(',', StringComparison.Ordinal)
            && !PlatformNames.Contains(candidate.Trim(), StringComparer.OrdinalIgnoreCase)
            && candidate.Count(char.IsLetter) >= 2
            && !candidate.Contains('.', StringComparison.Ordinal);

    private static bool IsValidLocationCandidate(string candidate)
        => candidate.Length is >= 2 and <= 120
            && !LooksLikeUiChrome(candidate);

    private static bool LooksLikeUiChrome(string candidate)
        => candidate.Contains("set alert", StringComparison.OrdinalIgnoreCase)
            || candidate.Contains("save", StringComparison.OrdinalIgnoreCase)
            || candidate.Contains("easy apply", StringComparison.OrdinalIgnoreCase)
            || candidate.Contains("apply", StringComparison.OrdinalIgnoreCase)
            || candidate.Contains("days ago", StringComparison.OrdinalIgnoreCase)
            || candidate.Contains("applicants", StringComparison.OrdinalIgnoreCase)
            || candidate.Contains("views", StringComparison.OrdinalIgnoreCase);

    private sealed record CompensationCandidate(
        string Text,
        decimal Minimum,
        decimal Maximum,
        string? Currency,
        ExtractionConfidence CurrencyConfidence,
        string? Evidence,
        string? CurrencyEvidence,
        int Score);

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

    [GeneratedRegex(@"\b(fully remote|remote position|remote role|work from home|distributed team|remote within canada|canada remote|remote anywhere in canada|remote)\b", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
    private static partial Regex RemoteArrangementRegex();

    [GeneratedRegex(@"\b(hybrid|days per week in office|in-office days|combination of remote and office work)\b", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
    private static partial Regex HybridArrangementRegex();

    [GeneratedRegex(@"\b(on-site|onsite|in office five days|office-based|must work from the office)\b", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
    private static partial Regex OnSiteArrangementRegex();

    [GeneratedRegex(@"([^.]*\b(remote|hybrid|onsite|on-site|in office|office attendance|time zone|province|country|eligible locations|work from home)\b[^.]*)", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
    private static partial Regex RemotePolicyRegex();

    [GeneratedRegex(@"(?<label>base salary|annual salary|compensation|pay range|expected salary range|expected salary ranges|expected range for the role)?[^\n]{0,80}?(?<currency>CAD|CA\$|Canadian dollars|USD|US\$|US dollars)?\s*\$?\s*(?<min>\d{2,3}(?:,\d{3})+(?:\.\d+)?|\d{2,3}(?:\.\d+)?)(?<minsuffix>k)?\s*(?:-|to)\s*\$?\s*(?<max>\d{2,3}(?:,\d{3})+(?:\.\d+)?|\d{2,3}(?:\.\d+)?)(?<maxsuffix>k)?\s*(?<currencytail>CAD|CA\$|Canadian dollars|USD|US\$|US dollars)?", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
    private static partial Regex CompensationRegex();

    [GeneratedRegex(@"\b\d+\+?\s+years?\b", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
    private static partial Regex ExperienceRegex();

    [GeneratedRegex(@"\b(full[- ]time|part[- ]time|contract|temporary|temp|internship|intern)\b", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
    private static partial Regex EmploymentTypeRegex();
}
