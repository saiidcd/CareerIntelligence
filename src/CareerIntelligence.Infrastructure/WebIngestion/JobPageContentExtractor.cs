using System.Text;
using System.Text.Json;
using AngleSharp.Dom;
using AngleSharp.Html.Dom;
using AngleSharp.Html.Parser;
using CareerIntelligence.Application.Opportunities;
using CareerIntelligence.Domain;
using Microsoft.Extensions.Logging;

namespace CareerIntelligence.Infrastructure.WebIngestion;

internal sealed class JobPageContentExtractor(
    JobPageRetrievalOptions options,
    ILogger<JobPageContentExtractor>? logger = null) : IJobPageContentExtractor
{
    private static readonly string[] ChallengeSignals =
    [
        "verify you are human",
        "enable javascript",
        "access denied",
        "sign in to continue",
        "captcha",
        "cloudflare",
        "bot detection"
    ];

    private static readonly string[] AuthenticationSignals =
    [
        "sign in to continue",
        "log in",
        "login required",
        "authentication required"
    ];

    private static readonly string[] JobSignals =
    [
        "responsibilities",
        "qualifications",
        "requirements",
        "what you'll do",
        "about the role",
        "job description",
        "apply",
        "experience"
    ];

    private static readonly string[] ActionSignals =
    [
        "set alert",
        "save",
        "apply",
        "easy apply",
        "sign in",
        "join now",
        "show more",
        "show less",
        "report this job",
        "create job alert",
        "get notified",
        "share",
        "follow"
    ];

    private static readonly string[] TelemetrySignals =
    [
        "days ago",
        "applicants",
        "people clicked apply",
        "views",
        "followers",
        "connections",
        "promoted",
        "actively reviewing applicants"
    ];

    private readonly HtmlParser _htmlParser = new();

    public JobPageContentExtractionResult Extract(WebPageDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);

        if (string.Equals(document.ContentType, "text/plain", StringComparison.OrdinalIgnoreCase))
        {
            return EvaluateText(document.Content, JobPageContentSource.PlainText, document.PageTitle, [], null);
        }

        var documentNode = _htmlParser.ParseDocument(document.Content);
        var pageTitle = documentNode.Title;
        var warnings = new List<JobPageContentWarning>();

        var jsonLdText = TryExtractFromJsonLd(documentNode, document.FinalUrl, warnings);
        if (!string.IsNullOrWhiteSpace(jsonLdText))
        {
            var structuredResult = EvaluateText(
                jsonLdText,
                JobPageContentSource.JsonLdJobPosting,
                pageTitle,
                warnings,
                ExtractJsonLdMetadataHints(documentNode, document.FinalUrl));
            if (structuredResult.IsSuccessful)
            {
                return structuredResult;
            }
        }

        RemoveIgnoredNodes(documentNode);

        var mainCandidate = documentNode.QuerySelector("main, article");
        var heuristicCandidate = SelectHeuristicCandidate(documentNode);
        var root = mainCandidate ?? heuristicCandidate ?? documentNode.Body;
        if (root is null)
        {
            return Failure(JobPageContentFailureReason.EmptyContent, pageTitle, warnings, "This page did not contain a complete public job posting. Please paste the posting text instead.");
        }

        var extractedText = NormalizeExtractedText(ToReadableText(root));
        var metadataHints = ExtractHtmlMetadataHints(documentNode, root, extractedText, pageTitle);
        var source = mainCandidate is not null
            ? JobPageContentSource.HtmlMainContent
            : JobPageContentSource.HtmlHeuristicContent;

        return EvaluateText(extractedText, source, pageTitle, warnings, metadataHints);
    }

    private JobPageContentExtractionResult EvaluateText(
        string? text,
        JobPageContentSource source,
        string? pageTitle,
        IReadOnlyList<JobPageContentWarning> warnings,
        JobPageMetadataHints? metadataHints)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return Failure(JobPageContentFailureReason.EmptyContent, pageTitle, warnings, "This page did not contain a complete public job posting. Please paste the posting text instead.");
        }

        var normalized = NormalizeExtractedText(text);
        var lowered = normalized.ToLowerInvariant();

        if (ContainsAny(lowered, ChallengeSignals))
        {
            return Failure(JobPageContentFailureReason.ChallengePage, pageTitle, warnings, "This page could not be retrieved as a complete public job posting. Please paste the posting text instead.");
        }

        if (ContainsAny(lowered, AuthenticationSignals))
        {
            return Failure(JobPageContentFailureReason.AuthenticationRequired, pageTitle, warnings, "This page could not be retrieved as a complete public job posting. Please paste the posting text instead.");
        }

        if (normalized.Length < options.MinimumExtractedTextLength)
        {
            var dynamicWarnings = warnings.ToList();
            dynamicWarnings.Add(new JobPageContentWarning(
                JobPageContentWarningCode.DynamicPageLikely,
                "The page may require browser rendering, so the extracted content could be incomplete."));

            return Failure(JobPageContentFailureReason.IncompleteContent, pageTitle, dynamicWarnings, "The job posting could not be retrieved from this page. You can paste the posting text instead.");
        }

        if (!ContainsEnoughJobSignals(lowered))
        {
            return Failure(JobPageContentFailureReason.IncompleteContent, pageTitle, warnings, "The job posting could not be retrieved from this page. You can paste the posting text instead.");
        }

        return new JobPageContentExtractionResult(
            IsSuccessful: true,
            ExtractedText: normalized,
            Source: source,
            PageTitle: pageTitle,
            Warnings: warnings,
            MetadataHints: metadataHints);
    }

    private static JobPageContentExtractionResult Failure(
        JobPageContentFailureReason reason,
        string? pageTitle,
        IReadOnlyList<JobPageContentWarning> warnings,
        string message)
        => new(
            IsSuccessful: false,
            ExtractedText: null,
            Source: JobPageContentSource.None,
            PageTitle: pageTitle,
            Warnings: warnings,
            MetadataHints: null,
            FailureReason: reason,
            FailureMessage: message);

    private string? TryExtractFromJsonLd(IHtmlDocument document, Uri finalUrl, List<JobPageContentWarning> warnings)
    {
        var scripts = document.QuerySelectorAll("script[type='application/ld+json']");
        var candidates = new List<JsonElement>();

        foreach (var script in scripts)
        {
            var content = script.TextContent;
            if (string.IsNullOrWhiteSpace(content))
            {
                continue;
            }

            try
            {
                using var json = JsonDocument.Parse(content);
                CollectJobPostingCandidates(json.RootElement, candidates);
            }
            catch (JsonException)
            {
                warnings.Add(new JobPageContentWarning(
                    JobPageContentWarningCode.MalformedJsonLdIgnored,
                    "Malformed structured job data was ignored while other extraction methods continued."));
            }
        }

        if (candidates.Count == 0)
        {
            return null;
        }

        JsonElement selected = candidates[0];
        if (candidates.Count > 1)
        {
            var matched = candidates.FirstOrDefault(candidate => UrlMatches(candidate, finalUrl));
            if (matched.ValueKind != JsonValueKind.Undefined)
            {
                selected = matched;
            }
            else
            {
                warnings.Add(new JobPageContentWarning(
                    JobPageContentWarningCode.MultipleJobPostingsDetected,
                    "Multiple job postings were detected on this page, so one posting was chosen conservatively."));
            }
        }

        var builder = new StringBuilder();
        AddSection(builder, "Company", GetNestedString(selected, "hiringOrganization", "name"));
        AddSection(builder, "Title", GetString(selected, "title"));
        AddSection(builder, "Location", ExtractLocation(selected));
        AddSection(builder, "Work arrangement", ExtractWorkArrangement(selected));
        AddSection(builder, "Compensation", ExtractCompensation(selected, warnings));
        AddSection(builder, "Description", HtmlToReadableFragment(GetString(selected, "description")));
        AddSection(builder, "Employment type", JoinValues(GetValues(selected, "employmentType")));
        AddSection(builder, "Date posted", GetString(selected, "datePosted"));
        AddSection(builder, "Valid through", GetString(selected, "validThrough"));

        return NormalizeExtractedText(builder.ToString());
    }

    private JobPageMetadataHints? ExtractJsonLdMetadataHints(IHtmlDocument document, Uri finalUrl)
    {
        var scripts = document.QuerySelectorAll("script[type='application/ld+json']");
        var candidates = new List<JsonElement>();

        foreach (var script in scripts)
        {
            if (string.IsNullOrWhiteSpace(script.TextContent))
            {
                continue;
            }

            try
            {
                using var json = JsonDocument.Parse(script.TextContent);
                CollectJobPostingCandidates(json.RootElement, candidates);
            }
            catch (JsonException)
            {
                // ignored here because warning creation already happens during text extraction
            }
        }

        if (candidates.Count == 0)
        {
            return null;
        }

        var selected = candidates.FirstOrDefault(candidate => UrlMatches(candidate, finalUrl));
        if (selected.ValueKind == JsonValueKind.Undefined)
        {
            selected = candidates[0];
        }

        var company = CreateStringHint(GetNestedString(selected, "hiringOrganization", "name"), ExtractionConfidence.High, "JSON-LD hiringOrganization.name");
        var title = CreateStringHint(GetString(selected, "title"), ExtractionConfidence.High, "JSON-LD title");
        var location = CreateStringHint(ExtractLocation(selected), ExtractionConfidence.High, "JSON-LD jobLocation");
        var workArrangement = CreateWorkArrangementHint(MapWorkArrangement(ExtractWorkArrangement(selected)), ExtractionConfidence.High, "JSON-LD jobLocationType");
        var employmentType = CreateEmploymentTypeHint(MapEmploymentType(JoinValues(GetValues(selected, "employmentType"))), ExtractionConfidence.High, "JSON-LD employmentType");

        if (company is null && title is null && location is null && workArrangement is null && employmentType is null)
        {
            return null;
        }

        return new JobPageMetadataHints(company, title, location, workArrangement, employmentType);
    }

    private static void CollectJobPostingCandidates(JsonElement element, List<JsonElement> candidates)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Array:
                foreach (var item in element.EnumerateArray())
                {
                    CollectJobPostingCandidates(item, candidates);
                }

                break;
            case JsonValueKind.Object:
                if (IsJobPosting(element))
                {
                    candidates.Add(element.Clone());
                }

                if (element.TryGetProperty("@graph", out var graph))
                {
                    CollectJobPostingCandidates(graph, candidates);
                }

                foreach (var property in element.EnumerateObject())
                {
                    if (property.NameEquals("@graph"))
                    {
                        continue;
                    }

                    if (property.Value.ValueKind is JsonValueKind.Object or JsonValueKind.Array)
                    {
                        CollectJobPostingCandidates(property.Value, candidates);
                    }
                }

                break;
        }
    }

    private static bool IsJobPosting(JsonElement element)
    {
        if (!element.TryGetProperty("@type", out var typeElement))
        {
            return false;
        }

        return typeElement.ValueKind switch
        {
            JsonValueKind.String => string.Equals(typeElement.GetString(), "JobPosting", StringComparison.OrdinalIgnoreCase),
            JsonValueKind.Array => typeElement.EnumerateArray().Any(item =>
                item.ValueKind == JsonValueKind.String
                && string.Equals(item.GetString(), "JobPosting", StringComparison.OrdinalIgnoreCase)),
            _ => false
        };
    }

    private static bool UrlMatches(JsonElement element, Uri finalUrl)
    {
        var value = GetString(element, "url");
        return Uri.TryCreate(value, UriKind.Absolute, out var candidate)
            && string.Equals(candidate.GetLeftPart(UriPartial.Path), finalUrl.GetLeftPart(UriPartial.Path), StringComparison.OrdinalIgnoreCase);
    }

    private static string? ExtractLocation(JsonElement element)
    {
        var locations = new List<string>();

        if (element.TryGetProperty("jobLocation", out var jobLocation))
        {
            locations.AddRange(ExtractAddressStrings(jobLocation));
        }

        if (element.TryGetProperty("applicantLocationRequirements", out var applicantRequirements))
        {
            locations.AddRange(ExtractAddressStrings(applicantRequirements));
        }

        return JoinValues(locations);
    }

    private static IEnumerable<string> ExtractAddressStrings(JsonElement element)
    {
        if (element.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in element.EnumerateArray())
            {
                foreach (var nested in ExtractAddressStrings(item))
                {
                    yield return nested;
                }
            }

            yield break;
        }

        if (element.ValueKind != JsonValueKind.Object)
        {
            yield break;
        }

        if (element.TryGetProperty("address", out var address))
        {
            var parts = new[]
            {
                GetString(address, "addressLocality"),
                GetString(address, "addressRegion"),
                GetString(address, "addressCountry")
            }.Where(value => !string.IsNullOrWhiteSpace(value));

            var rendered = string.Join(", ", parts);
            if (!string.IsNullOrWhiteSpace(rendered))
            {
                yield return rendered;
            }
        }
    }

    private static string? ExtractWorkArrangement(JsonElement element)
    {
        var locationType = GetString(element, "jobLocationType");
        if (!string.IsNullOrWhiteSpace(locationType))
        {
            return locationType;
        }

        return null;
    }

    private static string? ExtractCompensation(JsonElement element, List<JobPageContentWarning> warnings)
    {
        if (!element.TryGetProperty("baseSalary", out var baseSalary) || baseSalary.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        var currency = GetString(baseSalary, "currency");
        var valueNode = baseSalary.TryGetProperty("value", out var value) ? value : baseSalary;
        if (valueNode.ValueKind != JsonValueKind.Object)
        {
            warnings.Add(new JobPageContentWarning(
                JobPageContentWarningCode.StructuredCompensationCouldNotBeNormalized,
                "Structured compensation data was present but could not be normalized cleanly."));
            return null;
        }

        var min = GetDecimal(valueNode, "minValue");
        var max = GetDecimal(valueNode, "maxValue");
        var unit = GetString(valueNode, "unitText");

        if (min is null && max is null)
        {
            warnings.Add(new JobPageContentWarning(
                JobPageContentWarningCode.StructuredCompensationCouldNotBeNormalized,
                "Structured compensation data was present but could not be normalized cleanly."));
            return null;
        }

        return $"{currency} {min?.ToString("0.##")} - {max?.ToString("0.##")} {unit}".Trim();
    }

    private static decimal? GetDecimal(JsonElement element, string propertyName)
    {
        if (!element.TryGetProperty(propertyName, out var value))
        {
            return null;
        }

        return value.ValueKind switch
        {
            JsonValueKind.Number when value.TryGetDecimal(out var number) => number,
            JsonValueKind.String when decimal.TryParse(value.GetString(), out var number) => number,
            _ => null
        };
    }

    private static string? GetNestedString(JsonElement element, string propertyName, string nestedPropertyName)
        => element.TryGetProperty(propertyName, out var nested)
            ? GetString(nested, nestedPropertyName)
            : null;

    private static string? GetString(JsonElement element, string propertyName)
    {
        if (!element.TryGetProperty(propertyName, out var value))
        {
            return null;
        }

        return value.ValueKind switch
        {
            JsonValueKind.String => value.GetString(),
            JsonValueKind.Number => value.ToString(),
            _ => null
        };
    }

    private static IEnumerable<string> GetValues(JsonElement element, string propertyName)
    {
        if (!element.TryGetProperty(propertyName, out var value))
        {
            yield break;
        }

        if (value.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in value.EnumerateArray())
            {
                if (item.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(item.GetString()))
                {
                    yield return item.GetString()!;
                }
            }

            yield break;
        }

        if (value.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(value.GetString()))
        {
            yield return value.GetString()!;
        }
    }

    private string HtmlToReadableFragment(string? html)
    {
        if (string.IsNullOrWhiteSpace(html))
        {
            return string.Empty;
        }

        var fragment = _htmlParser.ParseDocument($"<body>{html}</body>");
        return ToReadableText(fragment.Body ?? fragment.DocumentElement);
    }

    private static void AddSection(StringBuilder builder, string label, string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return;
        }

        if (builder.Length > 0)
        {
            builder.AppendLine();
        }

        builder.AppendLine(label);
        builder.AppendLine(value.Trim());
    }

    private static string? JoinValues(IEnumerable<string?> values)
    {
        var parts = values.Where(value => !string.IsNullOrWhiteSpace(value)).Select(value => value!.Trim()).Distinct().ToArray();
        return parts.Length == 0 ? null : string.Join(", ", parts);
    }

    private static void RemoveIgnoredNodes(IHtmlDocument document)
    {
        foreach (var selector in new[]
        {
            "script",
            "style",
            "noscript",
            "svg",
            "nav",
            "header",
            "footer",
            "aside",
            "form",
            "button",
            "input",
            "[role='button']",
            "[class*='cookie' i]",
            "[id*='cookie' i]",
            "[class*='consent' i]",
            "[id*='consent' i]",
            "[class*='related' i]",
            "[id*='related' i]",
            "[class*='social' i]",
            "[id*='social' i]",
            "[class*='share' i]",
            "[id*='share' i]",
            "[class*='signin' i]",
            "[id*='signin' i]",
            "[class*='login' i]",
            "[id*='login' i]",
            "[class*='modal' i]",
            "[id*='modal' i]"
        })
        {
            foreach (var node in document.QuerySelectorAll(selector).ToArray())
            {
                node.Remove();
            }
        }
    }

    private static IElement? SelectHeuristicCandidate(IHtmlDocument document)
    {
        var candidates = document.All.Where(element =>
            !string.IsNullOrWhiteSpace(element.TextContent)
            && element.TextContent.Trim().Length >= 100);

        return candidates
            .Select(element => new
            {
                Element = element,
                Score = ScoreElement(element)
            })
            .OrderByDescending(candidate => candidate.Score)
            .ThenByDescending(candidate => candidate.Element.TextContent.Length)
            .Select(candidate => candidate.Element)
            .FirstOrDefault(candidate => ScoreElement(candidate) > 0);
    }

    private static int ScoreElement(IElement element)
    {
        var score = 0;
        var signalText = $"{element.Id} {element.ClassName}".ToLowerInvariant();

        foreach (var signal in new[] { "job", "posting", "description", "position", "opening", "career", "requisition", "role" })
        {
            if (signalText.Contains(signal, StringComparison.Ordinal))
            {
                score += 5;
            }
        }

        if (element.LocalName is "main" or "article" or "section")
        {
            score += 4;
        }

        score += Math.Min(element.TextContent.Length / 500, 10);
        return score;
    }

    private static string ToReadableText(INode root)
    {
        var builder = new StringBuilder();
        AppendNodeText(root, builder, listPrefix: null);
        return builder.ToString();
    }

    private static void AppendNodeText(INode node, StringBuilder builder, string? listPrefix)
    {
        if (node is IText textNode)
        {
            var normalized = NormalizeInlineText(textNode.Text);
            if (!string.IsNullOrWhiteSpace(normalized))
            {
                builder.Append(normalized);
            }

            return;
        }

        if (node is not IElement element)
        {
            foreach (var child in node.ChildNodes)
            {
                AppendNodeText(child, builder, listPrefix);
            }

            return;
        }

        var tag = element.LocalName;
        if (tag == "br")
        {
            builder.AppendLine();
            return;
        }

        var startsBlock = tag is "h1" or "h2" or "h3" or "h4" or "h5" or "h6" or "p" or "div" or "section" or "article" or "main" or "ul" or "ol";
        if (startsBlock && builder.Length > 0 && builder[^1] != '\n')
        {
            builder.AppendLine();
        }

        if (tag == "li")
        {
            builder.Append("- ");
        }

        INode? previousChild = null;
        foreach (var child in element.ChildNodes)
        {
            if (previousChild is not null && ShouldSeparateSiblings(previousChild, child, element))
            {
                AppendSemanticBreak(builder, IsMetadataContainer(element) ? 1 : 2);
            }

            AppendNodeText(child, builder, tag is "ul" or "ol" ? "- " : listPrefix);
            previousChild = child;
        }

        if (tag == "li" || startsBlock)
        {
            builder.AppendLine();
        }
    }

    private static string NormalizeInlineText(string value)
        => string.Join(" ", value
            .Replace('\u00A0', ' ')
            .Split([' ', '\r', '\n', '\t'], StringSplitOptions.RemoveEmptyEntries));

    private static string NormalizeExtractedText(string value)
    {
        var lines = value
            .Replace("\r\n", "\n", StringComparison.Ordinal)
            .Split('\n')
            .Select(line => line.Trim())
            .Where(line => !ShouldDiscardLine(line))
            .ToList();

        var builder = new StringBuilder();
        var previousBlank = false;

        foreach (var line in lines)
        {
            if (string.IsNullOrWhiteSpace(line))
            {
                if (previousBlank)
                {
                    continue;
                }

                builder.AppendLine();
                previousBlank = true;
                continue;
            }

            builder.AppendLine(line);
            previousBlank = false;
        }

        return builder.ToString().Trim();
    }

    private static bool ContainsAny(string value, string[] signals)
        => signals.Any(signal => value.Contains(signal, StringComparison.OrdinalIgnoreCase));

    private static bool ContainsEnoughJobSignals(string value)
        => JobSignals.Count(signal => value.Contains(signal, StringComparison.OrdinalIgnoreCase)) >= 2
            || value.Contains("job", StringComparison.OrdinalIgnoreCase)
            || value.Contains("role", StringComparison.OrdinalIgnoreCase);

    private static bool ShouldDiscardLine(string line)
    {
        if (string.IsNullOrWhiteSpace(line))
        {
            return false;
        }

        var normalized = line.Trim();
        if (ActionSignals.Any(signal => normalized.Equals(signal, StringComparison.OrdinalIgnoreCase)))
        {
            return true;
        }

        var lowered = normalized.ToLowerInvariant();
        return TelemetrySignals.Any(signal => lowered.Contains(signal, StringComparison.OrdinalIgnoreCase));
    }

    private static bool ShouldSeparateSiblings(INode previousChild, INode child, IElement parent)
    {
        if (child is IText || previousChild is IText)
        {
            return false;
        }

        if (IsMetadataContainer(parent))
        {
            return true;
        }

        if (child is IElement childElement && previousChild is IElement previousElement)
        {
            return IsInlineMetadataTag(childElement.LocalName) && IsInlineMetadataTag(previousElement.LocalName);
        }

        return false;
    }

    private static bool IsInlineMetadataTag(string tag)
        => tag is "span" or "a" or "strong" or "em" or "dt" or "dd";

    private static bool IsMetadataContainer(IElement element)
    {
        var signal = $"{element.Id} {element.ClassName}";
        if (signal.Contains("metadata", StringComparison.OrdinalIgnoreCase)
            || signal.Contains("details", StringComparison.OrdinalIgnoreCase)
            || signal.Contains("badge", StringComparison.OrdinalIgnoreCase)
            || signal.Contains("pill", StringComparison.OrdinalIgnoreCase)
            || signal.Contains("tag", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        var shortChildren = element.Children
            .Count(child => IsInlineMetadataTag(child.LocalName) && NormalizeInlineText(child.TextContent).Length is > 0 and <= 80);

        return shortChildren >= 3;
    }

    private static void AppendSemanticBreak(StringBuilder builder, int lineBreaks)
    {
        if (builder.Length == 0)
        {
            return;
        }

        var normalizedBreaks = 0;
        for (var index = builder.Length - 1; index >= 0 && builder[index] == '\n'; index--)
        {
            normalizedBreaks++;
        }

        while (normalizedBreaks < lineBreaks)
        {
            builder.AppendLine();
            normalizedBreaks++;
        }
    }

    private JobPageMetadataHints? ExtractHtmlMetadataHints(IHtmlDocument document, IElement root, string extractedText, string? pageTitle)
    {
        var headerTitle = ExtractHeaderTitleHint(document, root, pageTitle);
        var metadataTokens = ExtractMetadataTokens(document, root);
        if (metadataTokens.Count > 0)
        {
            return BuildMetadataHints(metadataTokens, pageTitle, headerTitle);
        }

        return BuildMetadataHints(
            extractedText
                .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Take(16)
                .Select(line => new MetadataPillCandidate(line, line.Trim(), "text", "fallback-text"))
                .ToList(),
            pageTitle,
            headerTitle);
    }

    private static List<MetadataPillCandidate> ExtractMetadataTokens(IHtmlDocument document, IElement root)
    {
        var tokens = new List<MetadataPillCandidate>();
        var containers = document.QuerySelectorAll(".metadata, [class*='metadata' i], [class*='details' i], [class*='pill' i], [class*='badge' i]")
            .OfType<IElement>()
            .ToList();

        var heading = root.QuerySelector("h1");
        if (heading is not null)
        {
            foreach (var nearby in EnumerateNearbyMetadataContainers(heading))
            {
                if (!containers.Contains(nearby))
                {
                    containers.Add(nearby);
                }
            }
        }

        foreach (var container in containers)
        {
            foreach (var child in container.QuerySelectorAll("span, a, li, dt, dd"))
            {
                var original = child.TextContent.Trim();
                var token = NormalizeInlineText(child.TextContent);
                if (!string.IsNullOrWhiteSpace(token))
                {
                    tokens.Add(new MetadataPillCandidate(
                        original,
                        token,
                        container.LocalName,
                        DescribeContainer(container)));
                }
            }
        }

        return tokens
            .DistinctBy(candidate => (candidate.NormalizedText, candidate.ContainerDescriptor))
            .ToList();
    }

    private static IEnumerable<IElement> EnumerateNearbyMetadataContainers(IElement heading)
    {
        if (heading.ParentElement is { } parent)
        {
            foreach (var sibling in parent.Children.OfType<IElement>())
            {
                if (sibling != heading && IsMetadataContainer(sibling))
                {
                    yield return sibling;
                }
            }
        }

        var current = heading.ParentElement;
        for (var depth = 0; depth < 3 && current is not null; depth++, current = current.ParentElement)
        {
            foreach (var sibling in current.Children.OfType<IElement>())
            {
                if (sibling == heading || sibling == current)
                {
                    continue;
                }

                if (ContainsLikelyMetadataPills(sibling))
                {
                    yield return sibling;
                }

                foreach (var descendant in sibling.QuerySelectorAll("div, section, ul, ol, p, a").OfType<IElement>())
                {
                    if (ContainsLikelyMetadataPills(descendant))
                    {
                        yield return descendant;
                    }
                }
            }
        }
    }

    private static bool ContainsLikelyMetadataPills(IElement element)
    {
        if (IsMetadataContainer(element))
        {
            return true;
        }

        var shortLinkedTokens = element.QuerySelectorAll("a span, a, span")
            .Select(node => NormalizeInlineText(node.TextContent))
            .Count(text => text.Length is > 0 and <= 80);

        if (shortLinkedTokens >= 2)
        {
            return true;
        }

        var pillSignals = element.QuerySelectorAll("a, span")
            .Select(node => NormalizeInlineText(node.TextContent))
            .Where(text => text.Length is > 0 and <= 80)
            .ToList();

        return pillSignals.Any(text => TryMapWorkArrangement(text, out _))
            || pillSignals.Any(text => TryMapEmploymentType(text, out _))
            || pillSignals.Count(text => LooksLikeLocation(text)) >= 1;
    }

    private static string DescribeContainer(IElement element)
    {
        var className = string.IsNullOrWhiteSpace(element.ClassName) ? "(no-class)" : element.ClassName.Trim();
        return $"{element.LocalName}:{className}";
    }

    private JobPageMetadataHints? BuildMetadataHints(
        IReadOnlyList<MetadataPillCandidate> candidates,
        string? pageTitle,
        ExtractedField<string>? explicitTitle)
    {
        var normalizedCandidates = candidates
            .Where(candidate => !string.IsNullOrWhiteSpace(candidate.NormalizedText))
            .ToList();

        if (normalizedCandidates.Count == 0 && explicitTitle is null)
        {
            return null;
        }

        var title = explicitTitle;
        if (title is null)
        {
            var titleCandidate = normalizedCandidates.FirstOrDefault(candidate => LooksLikeTitle(candidate.NormalizedText, pageTitle));
            if (titleCandidate is not null)
            {
                title = CreateStringHint(titleCandidate.NormalizedText, ExtractionConfidence.High, titleCandidate.NormalizedText);
            }
        }

        ExtractedField<string>? company = null;
        ExtractedField<string>? location = null;
        ExtractedField<WorkArrangement>? workArrangement = null;
        ExtractedField<EmploymentType>? employmentType = null;

        foreach (var candidate in normalizedCandidates)
        {
            if (title is not null && string.Equals(candidate.NormalizedText, title.Value, StringComparison.OrdinalIgnoreCase))
            {
                LogMetadataPillDecision(candidate, "Title", accepted: false, "Matches the title candidate and is not treated as a listing pill.");
                continue;
            }

            if (ShouldDiscardLine(candidate.NormalizedText))
            {
                LogMetadataPillDecision(candidate, "DiscardFilter", accepted: false, "Rejected as UI chrome or posting telemetry.");
                continue;
            }

            if (IsValidCompanyCandidate(candidate.NormalizedText))
            {
                if (company is null)
                {
                    company = CreateStringHint(candidate.NormalizedText, ExtractionConfidence.High, candidate.NormalizedText);
                    LogMetadataPillDecision(candidate, "Company", accepted: true, "Accepted as the company metadata hint.");
                }
                else
                {
                    LogMetadataPillDecision(candidate, "Company", accepted: false, "Rejected because the company metadata hint was already assigned.");
                }

                continue;
            }

            if (LooksLikeLocation(candidate.NormalizedText))
            {
                if (location is null)
                {
                    location = CreateStringHint(candidate.NormalizedText, ExtractionConfidence.High, candidate.NormalizedText);
                    LogMetadataPillDecision(candidate, "Location", accepted: true, "Accepted as the location metadata hint.");
                }
                else
                {
                    LogMetadataPillDecision(candidate, "Location", accepted: false, "Rejected because the location metadata hint was already assigned.");
                }

                continue;
            }

            if (TryMapWorkArrangement(candidate.NormalizedText, out var arrangement))
            {
                if (workArrangement is null)
                {
                    workArrangement = CreateWorkArrangementHint(arrangement, ExtractionConfidence.High, candidate.NormalizedText);
                    LogMetadataPillDecision(candidate, "WorkArrangement", accepted: true, $"Accepted as work arrangement '{arrangement}'.");
                }
                else
                {
                    LogMetadataPillDecision(candidate, "WorkArrangement", accepted: false, $"Rejected because work arrangement '{workArrangement.Value}' was already assigned.");
                }

                continue;
            }

            if (TryMapEmploymentType(candidate.NormalizedText, out var employment))
            {
                if (employmentType is null)
                {
                    employmentType = CreateEmploymentTypeHint(employment, ExtractionConfidence.High, candidate.NormalizedText);
                    LogMetadataPillDecision(candidate, "EmploymentType", accepted: true, $"Accepted as employment type '{employment}'.");
                }
                else
                {
                    LogMetadataPillDecision(candidate, "EmploymentType", accepted: false, $"Rejected because employment type '{employmentType.Value}' was already assigned.");
                }

                continue;
            }

            LogMetadataPillDecision(candidate, "Unclaimed", accepted: false, "No metadata parser claimed this header candidate.");
        }

        if (company is null && title is null && location is null && workArrangement is null && employmentType is null)
        {
            return null;
        }

        return new JobPageMetadataHints(company, title, location, workArrangement, employmentType);
    }

    private static bool LooksLikeTitle(string line, string? pageTitle)
    {
        if (string.IsNullOrWhiteSpace(line) || line.Length is < 4 or > 120)
        {
            return false;
        }

        if (!string.IsNullOrWhiteSpace(pageTitle)
            && (line.Contains(pageTitle, StringComparison.OrdinalIgnoreCase)
                || pageTitle.Contains(line, StringComparison.OrdinalIgnoreCase)))
        {
            return true;
        }

        return line.Contains("engineer", StringComparison.OrdinalIgnoreCase)
            || line.Contains("manager", StringComparison.OrdinalIgnoreCase)
            || line.Contains("director", StringComparison.OrdinalIgnoreCase)
            || line.Contains("lead", StringComparison.OrdinalIgnoreCase)
            || line.Contains("architect", StringComparison.OrdinalIgnoreCase);
    }

    private static ExtractedField<string>? ExtractHeaderTitleHint(IHtmlDocument document, IElement root, string? pageTitle)
    {
        foreach (var heading in EnumerateTitleHeadings(root, document))
        {
            var normalized = NormalizeInlineText(heading.TextContent);
            if (!LooksLikeHeaderTitle(normalized, pageTitle))
            {
                continue;
            }

            return CreateStringHint(normalized, ExtractionConfidence.High, normalized);
        }

        return null;
    }

    private static IEnumerable<IElement> EnumerateTitleHeadings(IElement root, IHtmlDocument document)
    {
        var seen = new HashSet<IElement>();
        foreach (var scope in new IParentNode?[] { root, document.Body, document.DocumentElement })
        {
            if (scope is null)
            {
                continue;
            }

            foreach (var heading in scope.QuerySelectorAll("h1, [role='heading'][aria-level='1']").OfType<IElement>())
            {
                if (seen.Add(heading))
                {
                    yield return heading;
                }
            }
        }
    }

    private static bool LooksLikeHeaderTitle(string line, string? pageTitle)
    {
        if (string.IsNullOrWhiteSpace(line) || line.Length is < 4 or > 160)
        {
            return false;
        }

        if (ShouldDiscardLine(line)
            || line.Equals("about the role", StringComparison.OrdinalIgnoreCase)
            || line.Equals("job description", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return LooksLikeTitle(line, pageTitle);
    }

    private static bool IsValidCompanyCandidate(string line)
        => line.Length is >= 2 and <= 80
            && !LooksLikeLocation(line)
            && !TryMapWorkArrangement(line, out _)
            && !TryMapEmploymentType(line, out _)
            && !ActionSignals.Any(signal => line.Contains(signal, StringComparison.OrdinalIgnoreCase))
            && !TelemetrySignals.Any(signal => line.Contains(signal, StringComparison.OrdinalIgnoreCase))
            && line.Count(char.IsLetter) >= 2;

    private static bool LooksLikeLocation(string line)
        => line.Contains(',', StringComparison.Ordinal)
            && (line.Contains("canada", StringComparison.OrdinalIgnoreCase)
                || line.Contains("ontario", StringComparison.OrdinalIgnoreCase)
                || line.Contains("british columbia", StringComparison.OrdinalIgnoreCase)
                || line.Contains("united states", StringComparison.OrdinalIgnoreCase)
                || line.Contains("usa", StringComparison.OrdinalIgnoreCase)
                || line.Contains("remote", StringComparison.OrdinalIgnoreCase));

    private static ExtractedField<string>? CreateStringHint(string? value, ExtractionConfidence confidence, string? evidence)
        => string.IsNullOrWhiteSpace(value)
            ? null
            : new ExtractedField<string>(value.Trim(), confidence, ExtractionSource.Deterministic, evidence?.Trim());

    private static ExtractedField<WorkArrangement>? CreateWorkArrangementHint(WorkArrangement arrangement, ExtractionConfidence confidence, string? evidence)
        => arrangement == WorkArrangement.Unknown
            ? null
            : new ExtractedField<WorkArrangement>(arrangement, confidence, ExtractionSource.Deterministic, evidence?.Trim());

    private static ExtractedField<EmploymentType>? CreateEmploymentTypeHint(EmploymentType employmentType, ExtractionConfidence confidence, string? evidence)
        => employmentType == EmploymentType.Unknown
            ? null
            : new ExtractedField<EmploymentType>(employmentType, confidence, ExtractionSource.Deterministic, evidence?.Trim());

    private static WorkArrangement MapWorkArrangement(string? value)
        => TryMapWorkArrangement(value, out var arrangement) ? arrangement : WorkArrangement.Unknown;

    private static bool TryMapWorkArrangement(string? value, out WorkArrangement arrangement)
    {
        var normalized = value?.Trim();
        arrangement = normalized?.ToLowerInvariant() switch
        {
            "remote" => WorkArrangement.Remote,
            "hybrid" => WorkArrangement.Hybrid,
            "on-site" or "onsite" => WorkArrangement.OnSite,
            _ => WorkArrangement.Unknown
        };

        return arrangement != WorkArrangement.Unknown;
    }

    private static EmploymentType MapEmploymentType(string? value)
        => TryMapEmploymentType(value, out var employmentType) ? employmentType : EmploymentType.Unknown;

    private static bool TryMapEmploymentType(string? value, out EmploymentType employmentType)
    {
        var normalized = value?.Trim().ToLowerInvariant();
        employmentType = normalized switch
        {
            "full-time" or "full time" => EmploymentType.FullTime,
            "part-time" or "part time" => EmploymentType.PartTime,
            "contract" => EmploymentType.Contract,
            "temporary" or "temp" => EmploymentType.Temporary,
            "internship" or "intern" => EmploymentType.Internship,
            _ => EmploymentType.Unknown
        };

        return employmentType != EmploymentType.Unknown;
    }

    private void LogMetadataPillDecision(MetadataPillCandidate candidate, string claimedParser, bool accepted, string reason)
    {
        if (logger is null || !logger.IsEnabled(LogLevel.Debug))
        {
            return;
        }

        logger.LogDebug(
            "Listing header metadata candidate. OriginalText={OriginalText} NormalizedText={NormalizedText} ContainerTag={ContainerTag} ContainerDescriptor={ContainerDescriptor} ClaimedParser={ClaimedParser} Accepted={Accepted} Reason={Reason}",
            candidate.OriginalText,
            candidate.NormalizedText,
            candidate.ContainerTag,
            candidate.ContainerDescriptor,
            claimedParser,
            accepted,
            reason);
    }

    private sealed record MetadataPillCandidate(
        string OriginalText,
        string NormalizedText,
        string ContainerTag,
        string ContainerDescriptor);
}
