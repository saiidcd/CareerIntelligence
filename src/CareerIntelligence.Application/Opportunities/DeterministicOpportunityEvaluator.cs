using System.Globalization;
using System.Text.RegularExpressions;
using CareerIntelligence.Domain;

namespace CareerIntelligence.Application.Opportunities;

public sealed partial class DeterministicOpportunityEvaluator : IOpportunityEvaluator
{
    public const string CurrentEvaluatorVersion = "deterministic-v3";

    public JobEvaluation Evaluate(
        Opportunity opportunity,
        CareerProfile profile,
        DateTimeOffset evaluatedAt,
        EvaluationTrigger trigger,
        string evaluatorVersion)
    {
        var evaluationId = Guid.NewGuid();
        var findings = new List<EvaluationFinding>();
        var structuredText = $"{opportunity.ResponsibilitiesText}\n{opportunity.RequiredQualificationsText}\n{opportunity.PreferredQualificationsText}\n{opportunity.RemotePolicyText}\n{opportunity.CompensationText}";
        var text = OpportunityContentHasher.Normalize($"{opportunity.Title}\n{opportunity.LocationText}\n{structuredText}\n{opportunity.RawPostingText}");
        var title = OpportunityContentHasher.Normalize(opportunity.Title);
        var location = OpportunityContentHasher.Normalize(opportunity.LocationText);

        var score = 50;
        score += EvaluateTitle(evaluationId, title, findings);
        score += EvaluateLeadership(evaluationId, text, findings);
        score += EvaluateDomains(evaluationId, text, profile, findings);
        score += EvaluateCapabilities(evaluationId, text, profile, findings);
        score += EvaluateLocation(evaluationId, opportunity, text, location, findings);
        score += EvaluateEmploymentType(evaluationId, opportunity, findings);
        score += EvaluateCompensation(evaluationId, opportunity, text, profile, findings);
        score += EvaluateNegativeIndicators(evaluationId, text, findings);
        ApplyHardExclusions(evaluationId, text, profile, findings);

        score = Math.Clamp(score, 0, 100);
        var recommendation = findings.Any(x => x.Type == FindingType.Exclusion)
            ? Recommendation.Skip
            : score switch
            {
                >= 80 => Recommendation.Apply,
                >= 65 => Recommendation.Review,
                >= 45 => Recommendation.Investigate,
                _ => Recommendation.Skip
            };

        return new JobEvaluation(
            evaluationId,
            opportunity.Id,
            profile.Id,
            profile.Version,
            score,
            recommendation,
            evaluatedAt,
            trigger,
            evaluatorVersion,
            findings);
    }

    private static int EvaluateTitle(Guid evaluationId, string title, List<EvaluationFinding> findings)
    {
        if (ContainsAny(title, ["director of engineering", "engineering director", "head of engineering", "vp engineering", "vice president engineering", "director of software engineering", "director of platform engineering", "director of data engineering"]))
        {
            findings.Add(CreateFinding(evaluationId, FindingType.Strength, "Title", "Director or VP title strongly matches the target profile.", 20, title));
            return 20;
        }

        if (Contains(title, "senior engineering manager"))
        {
            findings.Add(CreateFinding(evaluationId, FindingType.Strength, "Title", "Senior engineering manager is a strong near-match to the target level.", 12, title));
            return 12;
        }

        if (ContainsAny(title, ["engineering manager", "software manager"]))
        {
            findings.Add(CreateFinding(evaluationId, FindingType.Strength, "Title", "Manager-level title shows some fit, though below the target level.", 3, title));
            return 3;
        }

        if (ContainsAny(title, ["staff", "principal", "architect"]))
        {
            findings.Add(CreateFinding(evaluationId, FindingType.Concern, "Title", "The title suggests an individual-contributor path rather than organizational leadership.", -15, title));
            return -15;
        }

        if (ContainsAny(title, ["developer", "software engineer", "engineer", "programmer"]))
        {
            findings.Add(CreateFinding(evaluationId, FindingType.Concern, "Title", "The title appears primarily individual-contributor focused.", -25, title));
            return -25;
        }

        findings.Add(CreateFinding(evaluationId, FindingType.Unknown, "Title", "The title does not clearly indicate the desired leadership seniority.", 0, title));
        return 0;
    }

    private static int EvaluateLeadership(Guid evaluationId, string text, List<EvaluationFinding> findings)
    {
        var score = 0;

        if (ContainsAny(text, ["manage managers", "manages managers", "team of teams", "multiple teams", "multi-team", "engineering organization"]))
        {
            score = 20;
            findings.Add(CreateFinding(evaluationId, FindingType.Strength, "Leadership", "The posting describes multi-team or manager-of-managers leadership.", 20, ExtractEvidence(text, "team")));
        }
        else if (ContainsAny(text, ["organizational leadership", "engineering strategy", "cross-functional leadership", "organizational scaling"]))
        {
            score = 15;
            findings.Add(CreateFinding(evaluationId, FindingType.Strength, "Leadership", "The posting highlights organizational leadership expectations.", 15, ExtractEvidence(text, "lead")));
        }
        else if (ContainsAny(text, ["people managers", "performance management", "hiring and coaching"]))
        {
            score = 5;
            findings.Add(CreateFinding(evaluationId, FindingType.Strength, "Leadership", "The role includes direct people-management responsibilities.", 5, ExtractEvidence(text, "management")));
        }

        if (ContainsAny(text, ["hands-on coding", "mostly coding", "player-coach", "daily coding"]))
        {
            score = Math.Max(score - 10, -10);
            findings.Add(CreateFinding(evaluationId, FindingType.Concern, "Leadership", "The role appears materially hands-on, reducing leadership alignment.", -10, ExtractEvidence(text, "coding")));
        }

        return Math.Clamp(score, -10, 20);
    }

    private static int EvaluateDomains(Guid evaluationId, string text, CareerProfile profile, List<EvaluationFinding> findings)
    {
        var total = 0;

        foreach (var keyword in profile.Keywords.Where(x => x.Category == KeywordCategory.PreferredDomain))
        {
            if (!Contains(text, keyword.Phrase))
            {
                continue;
            }

            var impact = Math.Min(keyword.Weight, 4);
            if (total + impact > 10)
            {
                impact = 10 - total;
            }

            if (impact <= 0)
            {
                break;
            }

            total += impact;
            findings.Add(CreateFinding(evaluationId, FindingType.Strength, "Domain", $"Preferred domain signal found: {keyword.Phrase}.", impact, keyword.Phrase));
            if (total >= 10)
            {
                break;
            }
        }

        if (total == 0)
        {
            findings.Add(CreateFinding(evaluationId, FindingType.Unknown, "Domain", "No strong preferred domain alignment is explicit in the posting.", 0, null));
        }

        return total;
    }

    private static int EvaluateCapabilities(Guid evaluationId, string text, CareerProfile profile, List<EvaluationFinding> findings)
    {
        var total = 0;

        foreach (var keyword in profile.Keywords.Where(x => x.Category == KeywordCategory.PreferredCapability))
        {
            if (!Contains(text, keyword.Phrase))
            {
                continue;
            }

            var impact = Math.Min(keyword.Weight, 3);
            if (total + impact > 15)
            {
                impact = 15 - total;
            }

            if (impact <= 0)
            {
                break;
            }

            total += impact;
            findings.Add(CreateFinding(evaluationId, FindingType.Strength, "Capability", $"Preferred capability signal found: {keyword.Phrase}.", impact, keyword.Phrase));
            if (total >= 15)
            {
                break;
            }
        }

        foreach (var keyword in profile.Keywords.Where(x => x.Category == KeywordCategory.NegativeCapability))
        {
            if (!Contains(text, keyword.Phrase))
            {
                continue;
            }

            var penalty = -Math.Min(keyword.Weight, 3);
            if (total + penalty < -10)
            {
                penalty = -10 - total;
            }

            if (penalty >= 0)
            {
                break;
            }

            total += penalty;
            findings.Add(CreateFinding(evaluationId, FindingType.Concern, "Capability", $"Less-preferred capability emphasis found: {keyword.Phrase}.", penalty, keyword.Phrase));
            if (total <= -10)
            {
                break;
            }
        }

        return Math.Clamp(total, -10, 15);
    }

    private static int EvaluateLocation(Guid evaluationId, Opportunity opportunity, string text, string location, List<EvaluationFinding> findings)
    {
        var remotePolicy = OpportunityContentHasher.Normalize(opportunity.RemotePolicyText);
        var combined = OpportunityContentHasher.Normalize($"{text}\n{location}\n{remotePolicy}");

        if (ContainsAny(combined, ["us residents only", "must reside in the united states", "no canadian applicants"]))
        {
            findings.Add(CreateFinding(evaluationId, FindingType.Exclusion, "Location", "The posting explicitly excludes Canadian eligibility.", -30, opportunity.RemotePolicyText ?? ExtractEvidence(combined, "united states")));
            return -30;
        }

        if (opportunity.WorkArrangement == WorkArrangement.Remote
            && ContainsAny(combined, ["canada", "ontario", "alberta", "british columbia", "canadian"]))
        {
            findings.Add(CreateFinding(evaluationId, FindingType.Strength, "Location", "Structured remote eligibility indicates the role supports remote work in Canada.", 10, opportunity.RemotePolicyText ?? opportunity.LocationText));
            return 10;
        }

        if (ContainsAny(combined, ["remote anywhere in canada", "remote across canada", "canada remote", "remote - canada", "remote within canada"]))
        {
            findings.Add(CreateFinding(evaluationId, FindingType.Strength, "Location", "The role explicitly supports remote work in Canada.", 10, ExtractEvidence(combined, "canada")));
            return 10;
        }

        if (opportunity.WorkArrangement == WorkArrangement.Remote || Contains(combined, "remote"))
        {
            findings.Add(CreateFinding(evaluationId, FindingType.Unknown, "Location", "The role is remote, but Canadian eligibility is unclear.", 0, opportunity.RemotePolicyText ?? ExtractEvidence(combined, "remote")));
            return 0;
        }

        if (opportunity.WorkArrangement == WorkArrangement.Hybrid || ContainsAny(combined, ["hybrid toronto", "hybrid gta", "hybrid ontario", "greater toronto area"]))
        {
            findings.Add(CreateFinding(evaluationId, FindingType.Concern, "Location", "The role appears hybrid in Ontario or the GTA.", 0, opportunity.RemotePolicyText ?? opportunity.LocationText ?? ExtractEvidence(combined, "hybrid")));
            return 0;
        }

        if (opportunity.WorkArrangement == WorkArrangement.OnSite || ContainsAny(combined, ["on-site", "onsite", "in office", "new york", "san francisco", "seattle", "chicago", "boston"]))
        {
            findings.Add(CreateFinding(evaluationId, FindingType.Concern, "Location", "The role appears on-site or tied to an impractical location.", -20, opportunity.RemotePolicyText ?? opportunity.LocationText ?? ExtractEvidence(combined, "site")));
            return -20;
        }

        findings.Add(CreateFinding(evaluationId, FindingType.Unknown, "Location", "The posting does not clearly describe remote or geographic expectations.", 0, null));
        return 0;
    }

    private static int EvaluateCompensation(Guid evaluationId, Opportunity opportunity, string text, CareerProfile profile, List<EvaluationFinding> findings)
    {
        if (opportunity.MinimumBaseSalary is not null || opportunity.MaximumBaseSalary is not null || !string.IsNullOrWhiteSpace(opportunity.CompensationText))
        {
            return EvaluateStructuredCompensation(evaluationId, opportunity, profile, findings);
        }

        var match = CompensationRegex().Match(text);
        if (!match.Success)
        {
            findings.Add(CreateFinding(evaluationId, FindingType.Unknown, "Compensation", "No explicit compensation details were found.", 0, null));
            return 0;
        }

        var currency = match.Groups["currency"].Value.ToUpperInvariant();
        if (currency is not "CAD" and not "$CAD")
        {
            findings.Add(CreateFinding(evaluationId, FindingType.Unknown, "Compensation", "Compensation exists, but the currency is not clearly CAD. Fallback raw-text parsing was used.", 0, match.Value));
            return 0;
        }

        var minimum = ParseSalary(match.Groups["min"].Value, match.Groups["mink"].Value, match.Groups["suffix"].Value);
        var maximum = match.Groups["max"].Success
            ? ParseSalary(match.Groups["max"].Value, match.Groups["maxk"].Value, match.Groups["suffix"].Value)
            : minimum;

        if (maximum < profile.MinimumBaseSalary)
        {
            findings.Add(CreateFinding(evaluationId, FindingType.Concern, "Compensation", "The posted maximum salary is below the target threshold. Fallback raw-text parsing was used.", -15, match.Value));
            return -15;
        }

        if (minimum >= profile.MinimumBaseSalary)
        {
            findings.Add(CreateFinding(evaluationId, FindingType.Strength, "Compensation", "The posted CAD base salary meets or exceeds the target threshold. Fallback raw-text parsing was used.", 10, match.Value));
            return 10;
        }

        findings.Add(CreateFinding(evaluationId, FindingType.Unknown, "Compensation", "Compensation is present, but the minimum does not clearly confirm the target threshold. Fallback raw-text parsing was used.", 0, match.Value));
        return 0;
    }

    private static int EvaluateEmploymentType(Guid evaluationId, Opportunity opportunity, List<EvaluationFinding> findings)
    {
        return opportunity.EmploymentType switch
        {
            EmploymentType.Internship => AddEmploymentFinding(evaluationId, findings, FindingType.Concern, "Employment Type", "Internship is materially below the target seniority and compensation expectations.", -25, "Internship"),
            EmploymentType.Contract => AddEmploymentFinding(evaluationId, findings, FindingType.Unknown, "Employment Type", "Contract employment may be acceptable, but it is less aligned with a long-term leadership role.", 0, "Contract"),
            EmploymentType.FullTime => AddEmploymentFinding(evaluationId, findings, FindingType.Strength, "Employment Type", "Full-time employment matches the expected role structure.", 2, "Full-time"),
            _ => 0
        };
    }

    private static int AddEmploymentFinding(Guid evaluationId, List<EvaluationFinding> findings, FindingType type, string category, string explanation, int scoreImpact, string evidence)
    {
        findings.Add(CreateFinding(evaluationId, type, category, explanation, scoreImpact, evidence));
        return scoreImpact;
    }

    private static int EvaluateStructuredCompensation(Guid evaluationId, Opportunity opportunity, CareerProfile profile, List<EvaluationFinding> findings)
    {
        var evidence = opportunity.CompensationText ?? opportunity.RemotePolicyText;
        if (opportunity.MinimumBaseSalary is null && opportunity.MaximumBaseSalary is null)
        {
            findings.Add(CreateFinding(evaluationId, FindingType.Unknown, "Compensation", "Compensation text was captured, but no reliable structured salary amounts were available.", 0, evidence));
            return 0;
        }

        if (string.IsNullOrWhiteSpace(opportunity.CompensationCurrency))
        {
            findings.Add(CreateFinding(evaluationId, FindingType.Unknown, "Compensation", "Structured compensation exists, but the currency is unknown, so it was not compared to the CAD threshold.", 0, evidence));
            return 0;
        }

        if (!string.Equals(opportunity.CompensationCurrency, "CAD", StringComparison.Ordinal))
        {
            findings.Add(CreateFinding(evaluationId, FindingType.Unknown, "Compensation", $"Structured compensation uses {opportunity.CompensationCurrency}, so it was not compared numerically to the CAD threshold.", 0, evidence));
            return 0;
        }

        var minimum = opportunity.MinimumBaseSalary;
        var maximum = opportunity.MaximumBaseSalary;
        if (maximum is not null && maximum < profile.MinimumBaseSalary)
        {
            findings.Add(CreateFinding(evaluationId, FindingType.Concern, "Compensation", "Structured CAD maximum salary is below the target threshold.", -15, evidence));
            return -15;
        }

        if (minimum is not null && minimum >= profile.MinimumBaseSalary)
        {
            findings.Add(CreateFinding(evaluationId, FindingType.Strength, "Compensation", "Structured CAD base salary meets or exceeds the target threshold.", 10, evidence));
            return 10;
        }

        findings.Add(CreateFinding(evaluationId, FindingType.Unknown, "Compensation", "Structured compensation is present, but it does not clearly confirm the target threshold.", 0, evidence));
        return 0;
    }

    private static int EvaluateNegativeIndicators(Guid evaluationId, string text, List<EvaluationFinding> findings)
    {
        var total = 0;

        if (ContainsAny(text, ["individual contributor", "hands-on coding role", "deeply hands-on", "write code every day"]))
        {
            total -= 8;
            findings.Add(CreateFinding(evaluationId, FindingType.Concern, "Negative Indicators", "The role emphasizes individual-contributor ownership.", -8, ExtractEvidence(text, "individual")));
        }

        if (ContainsAny(text, ["site reliability engineering", "sre", "kubernetes"]))
        {
            total -= 7;
            findings.Add(CreateFinding(evaluationId, FindingType.Concern, "Negative Indicators", "The role leans heavily toward SRE or Kubernetes ownership.", -7, ExtractEvidence(text, "kubernetes")));
        }

        if (ContainsAny(text, ["machine learning research", "ml research", "research scientist", "data science research"]))
        {
            total -= 5;
            findings.Add(CreateFinding(evaluationId, FindingType.Concern, "Negative Indicators", "The posting includes research-heavy expectations outside the target lane.", -5, ExtractEvidence(text, "research")));
        }

        return Math.Clamp(total, -20, 0);
    }

    private static void ApplyHardExclusions(Guid evaluationId, string text, CareerProfile profile, List<EvaluationFinding> findings)
    {
        foreach (var keyword in profile.Keywords.Where(x => x.Category == KeywordCategory.HardExclusion))
        {
            if (Contains(text, keyword.Phrase))
            {
                findings.Add(CreateFinding(evaluationId, FindingType.Exclusion, "Hard Exclusion", $"Hard exclusion trigger found: {keyword.Phrase}.", -30, keyword.Phrase));
            }
        }
    }

    private static EvaluationFinding CreateFinding(Guid evaluationId, FindingType type, string category, string explanation, int scoreImpact, string? evidence)
        => new(Guid.NewGuid(), evaluationId, type, category, explanation, scoreImpact, evidence?.Length > 180 ? evidence[..180] : evidence);

    private static bool Contains(string haystack, string needle)
        => haystack.Contains(OpportunityContentHasher.Normalize(needle), StringComparison.Ordinal);

    private static bool ContainsAny(string haystack, IEnumerable<string> needles)
        => needles.Any(needle => Contains(haystack, needle));

    private static string? ExtractEvidence(string haystack, string term)
    {
        var index = haystack.IndexOf(term, StringComparison.Ordinal);
        if (index < 0)
        {
            return null;
        }

        var start = Math.Max(0, index - 30);
        var length = Math.Min(haystack.Length - start, 100);
        return haystack.Substring(start, length).Trim();
    }

    private static decimal ParseSalary(string whole, string thousands, string suffix)
    {
        var value = decimal.Parse(whole + thousands, CultureInfo.InvariantCulture);
        if (suffix.Contains('k', StringComparison.OrdinalIgnoreCase))
        {
            value *= 1000;
        }

        return value;
    }

    [GeneratedRegex(@"(?<currency>CAD|\$CAD|USD|\$|EUR)\s*(?<min>\d{2,3})(?<mink>\d{3})?\s*(?<suffix>k|000)?(?:\s*(?:-|to)\s*(?<max>\d{2,3})(?<maxk>\d{3})?\s*(?<suffix2>k|000)?)?", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
    private static partial Regex CompensationRegex();
}
