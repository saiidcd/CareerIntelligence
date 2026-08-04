using System.Globalization;
using System.Text.RegularExpressions;
using CareerIntelligence.Domain;

namespace CareerIntelligence.Application.Opportunities;

public sealed partial class DeterministicOpportunityEvaluator : IOpportunityEvaluator
{
    public const string CurrentEvaluatorVersion = "deterministic-v4";

    private const int BaselineScore = 50;
    private const int TitlePotentialCap = 20;
    private const int LocationPotentialCap = 10;
    private const int WorkArrangementPotentialCap = 10;
    private const int CompensationPotentialCap = 10;
    private const int ResponsibilitiesPotentialCap = 20;
    private const int RequiredQualificationsPotentialCap = 15;
    private const int PreferredQualificationsPotentialCap = 5;

    public JobEvaluation Evaluate(
        Opportunity opportunity,
        CareerProfile profile,
        DateTimeOffset evaluatedAt,
        EvaluationTrigger trigger,
        string evaluatorVersion)
    {
        var evaluationId = Guid.NewGuid();
        var findings = new List<EvaluationFinding>();

        var title = OpportunityContentHasher.Normalize(opportunity.Title);
        var location = OpportunityContentHasher.Normalize(opportunity.LocationText);
        var remotePolicy = OpportunityContentHasher.Normalize(opportunity.RemotePolicyText);
        var responsibilities = OpportunityContentHasher.Normalize(opportunity.ResponsibilitiesText);
        var requiredQualifications = OpportunityContentHasher.Normalize(opportunity.RequiredQualificationsText);
        var preferredQualifications = OpportunityContentHasher.Normalize(opportunity.PreferredQualificationsText);
        var compensationText = OpportunityContentHasher.Normalize(opportunity.CompensationText);
        var structuredText = OpportunityContentHasher.Normalize(
            $"{opportunity.Title}\n{opportunity.LocationText}\n{opportunity.RemotePolicyText}\n{opportunity.ResponsibilitiesText}\n{opportunity.RequiredQualificationsText}\n{opportunity.PreferredQualificationsText}\n{opportunity.CompensationText}");
        var completeText = OpportunityContentHasher.Normalize($"{structuredText}\n{opportunity.RawPostingText}");

        var outcomes = new List<CategoryOutcome>
        {
            EvaluateTitle(evaluationId, title, findings),
            EvaluateLocationEligibility(evaluationId, opportunity, profile, location, remotePolicy, findings),
            EvaluateWorkArrangement(evaluationId, opportunity, profile, remotePolicy, findings),
            EvaluateCompensation(evaluationId, opportunity, profile, compensationText, findings),
            EvaluateResponsibilities(evaluationId, responsibilities, findings),
            EvaluateRequiredQualifications(evaluationId, requiredQualifications, profile, findings),
            EvaluatePreferredQualifications(evaluationId, preferredQualifications, profile, findings)
        };

        var employmentTypeScore = EvaluateEmploymentType(evaluationId, opportunity, findings);
        var negativeIndicatorScore = EvaluateNegativeIndicators(evaluationId, completeText, findings);
        ApplyHardExclusions(evaluationId, completeText, profile, findings);

        var observedScore = Math.Clamp(
            BaselineScore
            + outcomes.Sum(x => x.Score)
            + employmentTypeScore
            + negativeIndicatorScore,
            0,
            100);

        var potentialScore = Math.Clamp(
            observedScore + outcomes.Where(x => x.IsMissing).Sum(x => x.PositivePotential),
            observedScore,
            100);

        var completenessPercent = CalculateCompletenessPercent(outcomes);
        var completenessStatus = DetermineCompletenessStatus(completenessPercent);
        var hasHardExclusion = findings.Any(x => x.Type == FindingType.Exclusion);
        var hasCriticalEligibilityUnknown = outcomes.Any(x => x.IsCriticalEligibilityUnknown);
        var recommendation = DetermineRecommendation(
            observedScore,
            potentialScore,
            hasHardExclusion,
            hasCriticalEligibilityUnknown,
            out var isProvisional);

        return new JobEvaluation(
            evaluationId,
            opportunity.Id,
            profile.Id,
            profile.Version,
            observedScore,
            recommendation,
            evaluatedAt,
            trigger,
            evaluatorVersion,
            findings,
            observedScore,
            potentialScore,
            completenessPercent,
            completenessStatus,
            isProvisional);
    }

    private static CategoryOutcome EvaluateTitle(Guid evaluationId, string title, List<EvaluationFinding> findings)
    {
        if (!HasMeaningfulTitle(title))
        {
            findings.Add(CreateFinding(evaluationId, FindingType.Unknown, "Title", "Title information was not available or could not be validated.", 0, null));
            return Missing("Title", 15, TitlePotentialCap);
        }

        if (ContainsAny(title, ["director of engineering", "engineering director", "head of engineering", "vp engineering", "vice president engineering", "director of software engineering", "director of platform engineering", "director of data engineering"]))
        {
            findings.Add(CreateFinding(evaluationId, FindingType.Strength, "Title", "Director or VP title strongly matches the target profile.", 20, title));
            return Available("Title", 15, 20);
        }

        if (Contains(title, "senior engineering manager"))
        {
            findings.Add(CreateFinding(evaluationId, FindingType.Strength, "Title", "Senior engineering manager is a strong near-match to the target level.", 12, title));
            return Available("Title", 15, 12);
        }

        if (ContainsAny(title, ["engineering manager", "software manager"]))
        {
            findings.Add(CreateFinding(evaluationId, FindingType.Strength, "Title", "Manager-level title shows some fit, though below the target level.", 3, title));
            return Available("Title", 15, 3);
        }

        if (ContainsAny(title, ["staff", "principal", "architect"]))
        {
            findings.Add(CreateFinding(evaluationId, FindingType.Concern, "Title", "The title suggests an individual-contributor path rather than organizational leadership.", -15, title));
            return Available("Title", 15, -15);
        }

        if (ContainsAny(title, ["developer", "software engineer", "engineer", "programmer"]))
        {
            findings.Add(CreateFinding(evaluationId, FindingType.Concern, "Title", "The title appears primarily individual-contributor focused.", -25, title));
            return Available("Title", 15, -25);
        }

        findings.Add(CreateFinding(evaluationId, FindingType.Unknown, "Title", "The title does not clearly indicate the desired leadership seniority.", 0, title));
        return Available("Title", 15, 0);
    }

    private static CategoryOutcome EvaluateLocationEligibility(
        Guid evaluationId,
        Opportunity opportunity,
        CareerProfile profile,
        string location,
        string remotePolicy,
        List<EvaluationFinding> findings)
    {
        var combined = OpportunityContentHasher.Normalize($"{location}\n{remotePolicy}");
        var hasStructuredLocationSignals = HasMeaningfulText(location) || HasMeaningfulText(remotePolicy);

        if (ContainsAny(combined, ["us residents only", "must reside in the united states", "no canadian applicants"]))
        {
            findings.Add(CreateFinding(evaluationId, FindingType.Exclusion, "Location", "The posting explicitly excludes Canadian eligibility.", -30, opportunity.RemotePolicyText ?? opportunity.LocationText));
            return Available("Location eligibility", 15, -30);
        }

        if (ContainsAny(combined, ["remote anywhere in canada", "remote across canada", "canada remote", "remote - canada", "remote within canada"])
            || (ContainsCanadaSignal(combined) && opportunity.WorkArrangement == WorkArrangement.Remote))
        {
            findings.Add(CreateFinding(evaluationId, FindingType.Strength, "Location", "The role explicitly supports remote work in Canada.", 10, opportunity.RemotePolicyText ?? opportunity.LocationText));
            return Available("Location eligibility", 15, 10);
        }

        if (ContainsCanadaSignal(location))
        {
            findings.Add(CreateFinding(evaluationId, FindingType.Strength, "Location", "The structured location indicates the role is in the eligible country.", 5, opportunity.LocationText));
            return Available("Location eligibility", 15, 5);
        }

        if (ContainsUsOnlySignal(location) || ContainsUsOnlySignal(remotePolicy))
        {
            findings.Add(CreateFinding(evaluationId, FindingType.Concern, "Location", "The structured location appears outside the eligible country.", -10, opportunity.LocationText ?? opportunity.RemotePolicyText));
            return Available("Location eligibility", 15, -10);
        }

        if (opportunity.WorkArrangement == WorkArrangement.Remote || Contains(combined, "remote"))
        {
            findings.Add(CreateFinding(evaluationId, FindingType.Unknown, "Location", "Location eligibility could not be confirmed.", 0, opportunity.RemotePolicyText ?? opportunity.LocationText));
            return Missing("Location eligibility", 15, LocationPotentialCap, isCriticalEligibilityUnknown: true, availabilityFraction: hasStructuredLocationSignals ? 0.5m : 0m);
        }

        if (!hasStructuredLocationSignals)
        {
            findings.Add(CreateFinding(evaluationId, FindingType.Unknown, "Location", "Location eligibility could not be confirmed.", 0, null));
            return Missing("Location eligibility", 15, LocationPotentialCap, isCriticalEligibilityUnknown: true);
        }

        findings.Add(CreateFinding(evaluationId, FindingType.Unknown, "Location", "Location eligibility could not be confirmed.", 0, opportunity.LocationText ?? opportunity.RemotePolicyText));
        return Missing("Location eligibility", 15, LocationPotentialCap, isCriticalEligibilityUnknown: true, availabilityFraction: 0.5m);
    }

    private static CategoryOutcome EvaluateWorkArrangement(
        Guid evaluationId,
        Opportunity opportunity,
        CareerProfile profile,
        string remotePolicy,
        List<EvaluationFinding> findings)
    {
        if (opportunity.WorkArrangement == WorkArrangement.Unknown)
        {
            findings.Add(CreateFinding(evaluationId, FindingType.Unknown, "Work Arrangement", "Work arrangement was not available in the retrieved page.", 0, opportunity.RemotePolicyText));
            return Missing(
                "Work arrangement",
                15,
                profile.RequiresRemote ? WorkArrangementPotentialCap : 0,
                isCriticalEligibilityUnknown: profile.RequiresRemote);
        }

        if (opportunity.WorkArrangement == WorkArrangement.Remote)
        {
            var score = profile.RequiresRemote ? 10 : 2;
            findings.Add(CreateFinding(evaluationId, FindingType.Strength, "Work Arrangement", "The structured work arrangement confirms the role is remote.", score, opportunity.RemotePolicyText ?? "Remote"));
            return Available("Work arrangement", 15, score);
        }

        if (opportunity.WorkArrangement == WorkArrangement.Hybrid)
        {
            var score = profile.RequiresRemote ? -5 : 0;
            findings.Add(CreateFinding(
                evaluationId,
                profile.RequiresRemote ? FindingType.Concern : FindingType.Unknown,
                "Work Arrangement",
                profile.RequiresRemote
                    ? "The structured work arrangement is hybrid, which conflicts with a remote-only search."
                    : "The structured work arrangement is hybrid.",
                score,
                opportunity.RemotePolicyText ?? "Hybrid"));
            return Available("Work arrangement", 15, score);
        }

        var onsiteScore = profile.RequiresRemote ? -15 : -5;
        findings.Add(CreateFinding(evaluationId, FindingType.Concern, "Work Arrangement", "The structured work arrangement is on-site.", onsiteScore, opportunity.RemotePolicyText ?? remotePolicy ?? "On-site"));
        return Available("Work arrangement", 15, onsiteScore);
    }

    private static CategoryOutcome EvaluateCompensation(
        Guid evaluationId,
        Opportunity opportunity,
        CareerProfile profile,
        string compensationText,
        List<EvaluationFinding> findings)
    {
        var hasText = HasMeaningfulText(compensationText);
        var hasStructuredAmounts = opportunity.MinimumBaseSalary is not null || opportunity.MaximumBaseSalary is not null;
        var evidence = opportunity.CompensationText ?? opportunity.RemotePolicyText;
        var compensationIsHardRequirement = profile.MinimumBaseSalary > 0;

        if (!hasText && !hasStructuredAmounts)
        {
            findings.Add(CreateFinding(evaluationId, FindingType.Unknown, "Compensation", "Compensation could not be evaluated.", 0, null));
            return Missing("Compensation", 15, CompensationPotentialCap, compensationIsHardRequirement);
        }

        if (!hasStructuredAmounts)
        {
            findings.Add(CreateFinding(evaluationId, FindingType.Unknown, "Compensation", "Compensation text was captured, but no reliable structured salary amounts were available.", 0, evidence));
            return Missing("Compensation", 15, CompensationPotentialCap, compensationIsHardRequirement, availabilityFraction: hasText ? 0.35m : 0m);
        }

        if (string.IsNullOrWhiteSpace(opportunity.CompensationCurrency))
        {
            findings.Add(CreateFinding(evaluationId, FindingType.Unknown, "Compensation", "Structured compensation exists, but the currency is unknown, so it could not be compared to the target threshold.", 0, evidence));
            return Missing("Compensation", 15, CompensationPotentialCap, compensationIsHardRequirement, availabilityFraction: 0.6m);
        }

        if (!string.Equals(opportunity.CompensationCurrency, profile.SalaryCurrency, StringComparison.Ordinal))
        {
            findings.Add(CreateFinding(evaluationId, FindingType.Unknown, "Compensation", $"Structured compensation uses {opportunity.CompensationCurrency}, so it was not compared numerically to the {profile.SalaryCurrency} threshold.", 0, evidence));
            return Missing("Compensation", 15, CompensationPotentialCap, compensationIsHardRequirement, availabilityFraction: 0.6m);
        }

        var minimum = opportunity.MinimumBaseSalary;
        var maximum = opportunity.MaximumBaseSalary;
        if (maximum is not null && maximum < profile.MinimumBaseSalary)
        {
            findings.Add(CreateFinding(evaluationId, FindingType.Concern, "Compensation", "Structured compensation is below the target threshold.", -15, evidence));
            return Available("Compensation", 15, -15);
        }

        if (minimum is not null && minimum >= profile.MinimumBaseSalary)
        {
            findings.Add(CreateFinding(evaluationId, FindingType.Strength, "Compensation", "Structured compensation meets or exceeds the target threshold.", 10, evidence));
            return Available("Compensation", 15, 10);
        }

        findings.Add(CreateFinding(evaluationId, FindingType.Unknown, "Compensation", "Compensation is present, but the minimum requirement could not be confirmed.", 0, evidence));
        return Available("Compensation", 15, 0, isCriticalEligibilityUnknown: compensationIsHardRequirement);
    }

    private static CategoryOutcome EvaluateResponsibilities(Guid evaluationId, string responsibilities, List<EvaluationFinding> findings)
    {
        if (!HasMeaningfulText(responsibilities))
        {
            findings.Add(CreateFinding(evaluationId, FindingType.Unknown, "Responsibilities", "Responsibilities were not available.", 0, null));
            return Missing("Responsibilities", 15, ResponsibilitiesPotentialCap);
        }

        var score = 0;

        if (ContainsAny(responsibilities, ["manage managers", "manages managers", "team of teams", "multiple teams", "multi-team", "engineering organization"]))
        {
            score = 20;
            findings.Add(CreateFinding(evaluationId, FindingType.Strength, "Responsibilities", "The responsibilities describe multi-team or manager-of-managers leadership.", 20, ExtractEvidence(responsibilities, "team")));
        }
        else if (ContainsAny(responsibilities, ["organizational leadership", "engineering strategy", "cross-functional leadership", "organizational scaling"]))
        {
            score = 15;
            findings.Add(CreateFinding(evaluationId, FindingType.Strength, "Responsibilities", "The responsibilities highlight organizational leadership expectations.", 15, ExtractEvidence(responsibilities, "lead")));
        }
        else if (ContainsAny(responsibilities, ["people managers", "performance management", "hiring and coaching"]))
        {
            score = 5;
            findings.Add(CreateFinding(evaluationId, FindingType.Strength, "Responsibilities", "The responsibilities include direct people-management expectations.", 5, ExtractEvidence(responsibilities, "management")));
        }

        if (ContainsAny(responsibilities, ["hands-on coding", "mostly coding", "player-coach", "daily coding"]))
        {
            score = Math.Max(score - 10, -10);
            findings.Add(CreateFinding(evaluationId, FindingType.Concern, "Responsibilities", "The responsibilities appear materially hands-on, reducing leadership alignment.", -10, ExtractEvidence(responsibilities, "coding")));
        }

        if (score == 0)
        {
            findings.Add(CreateFinding(evaluationId, FindingType.Unknown, "Responsibilities", "Responsibilities were available, but they do not clearly confirm leadership scope.", 0, responsibilities));
        }

        return Available("Responsibilities", 15, Math.Clamp(score, -10, 20));
    }

    private static CategoryOutcome EvaluateRequiredQualifications(
        Guid evaluationId,
        string requiredQualifications,
        CareerProfile profile,
        List<EvaluationFinding> findings)
    {
        if (!HasMeaningfulText(requiredQualifications))
        {
            findings.Add(CreateFinding(evaluationId, FindingType.Unknown, "Required Qualifications", "Required qualifications were not available.", 0, null));
            return Missing("Required qualifications", 20, RequiredQualificationsPotentialCap);
        }

        var score = 0;
        score += EvaluateKeywordStrengths(
            evaluationId,
            findings,
            requiredQualifications,
            profile.Keywords.Where(x => x.Category == KeywordCategory.PreferredDomain),
            "Required Qualifications",
            "Required qualification domain signal found",
            8,
            4);
        score += EvaluateKeywordStrengths(
            evaluationId,
            findings,
            requiredQualifications,
            profile.Keywords.Where(x => x.Category == KeywordCategory.PreferredCapability),
            "Required Qualifications",
            "Required qualification capability signal found",
            15,
            3,
            currentScore: score);
        score += EvaluateKeywordConcerns(
            evaluationId,
            findings,
            requiredQualifications,
            profile.Keywords.Where(x => x.Category == KeywordCategory.NegativeCapability),
            "Required Qualifications",
            "Less-preferred qualification emphasis found",
            -10,
            3,
            currentScore: score);

        if (score == 0)
        {
            findings.Add(CreateFinding(evaluationId, FindingType.Unknown, "Required Qualifications", "Required qualifications were available, but they do not clearly confirm the target strengths.", 0, requiredQualifications));
        }

        return Available("Required qualifications", 20, Math.Clamp(score, -10, RequiredQualificationsPotentialCap));
    }

    private static CategoryOutcome EvaluatePreferredQualifications(
        Guid evaluationId,
        string preferredQualifications,
        CareerProfile profile,
        List<EvaluationFinding> findings)
    {
        if (!HasMeaningfulText(preferredQualifications))
        {
            return Missing("Preferred qualifications", 5, PreferredQualificationsPotentialCap);
        }

        var score = EvaluateKeywordStrengths(
            evaluationId,
            findings,
            preferredQualifications,
            profile.Keywords.Where(x => x.Category == KeywordCategory.PreferredDomain || x.Category == KeywordCategory.PreferredCapability),
            "Preferred Qualifications",
            "Preferred qualification signal found",
            PreferredQualificationsPotentialCap,
            2);

        if (score == 0)
        {
            findings.Add(CreateFinding(evaluationId, FindingType.Unknown, "Preferred Qualifications", "Preferred qualifications were available, but they add little extra evidence.", 0, preferredQualifications));
        }

        return Available("Preferred qualifications", 5, Math.Clamp(score, 0, PreferredQualificationsPotentialCap));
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

    private static int EvaluateKeywordStrengths(
        Guid evaluationId,
        List<EvaluationFinding> findings,
        string text,
        IEnumerable<ProfileKeyword> keywords,
        string category,
        string explanationPrefix,
        int cap,
        int perKeywordCap,
        int currentScore = 0)
    {
        var total = currentScore;
        foreach (var keyword in keywords)
        {
            if (!Contains(text, keyword.Phrase))
            {
                continue;
            }

            var impact = Math.Min(keyword.Weight, perKeywordCap);
            if (total + impact > cap)
            {
                impact = cap - total;
            }

            if (impact <= 0)
            {
                break;
            }

            total += impact;
            findings.Add(CreateFinding(evaluationId, FindingType.Strength, category, $"{explanationPrefix}: {keyword.Phrase}.", impact, keyword.Phrase));
            if (total >= cap)
            {
                break;
            }
        }

        return total - currentScore;
    }

    private static int EvaluateKeywordConcerns(
        Guid evaluationId,
        List<EvaluationFinding> findings,
        string text,
        IEnumerable<ProfileKeyword> keywords,
        string category,
        string explanationPrefix,
        int floor,
        int perKeywordCap,
        int currentScore)
    {
        var total = currentScore;
        foreach (var keyword in keywords)
        {
            if (!Contains(text, keyword.Phrase))
            {
                continue;
            }

            var penalty = -Math.Min(keyword.Weight, perKeywordCap);
            if (total + penalty < floor)
            {
                penalty = floor - total;
            }

            if (penalty >= 0)
            {
                break;
            }

            total += penalty;
            findings.Add(CreateFinding(evaluationId, FindingType.Concern, category, $"{explanationPrefix}: {keyword.Phrase}.", penalty, keyword.Phrase));
            if (total <= floor)
            {
                break;
            }
        }

        return total - currentScore;
    }

    private static int CalculateCompletenessPercent(IEnumerable<CategoryOutcome> outcomes)
    {
        var weighted = outcomes.Sum(x => x.CompletenessWeight * x.AvailabilityFraction);
        return Math.Clamp((int)Math.Round(weighted, MidpointRounding.AwayFromZero), 0, 100);
    }

    private static EvaluationCompletenessStatus DetermineCompletenessStatus(int completenessPercent)
        => completenessPercent switch
        {
            < 40 => EvaluationCompletenessStatus.Incomplete,
            < 70 => EvaluationCompletenessStatus.PartiallyComplete,
            < 90 => EvaluationCompletenessStatus.SubstantiallyComplete,
            _ => EvaluationCompletenessStatus.Complete
        };

    private static Recommendation DetermineRecommendation(
        int observedScore,
        int potentialScore,
        bool hasHardExclusion,
        bool hasCriticalEligibilityUnknown,
        out bool isProvisional)
    {
        isProvisional = false;

        if (hasHardExclusion)
        {
            return Recommendation.Skip;
        }

        if (observedScore >= 80)
        {
            if (hasCriticalEligibilityUnknown)
            {
                isProvisional = true;
                return Recommendation.Review;
            }

            return Recommendation.Apply;
        }

        if (observedScore >= 65)
        {
            if (potentialScore >= 80)
            {
                isProvisional = true;
            }

            return Recommendation.Review;
        }

        if (observedScore >= 45)
        {
            if (potentialScore >= 65)
            {
                isProvisional = true;
            }

            return Recommendation.Investigate;
        }

        if (potentialScore >= 65)
        {
            isProvisional = true;
            return Recommendation.Investigate;
        }

        return Recommendation.Skip;
    }

    private static bool HasMeaningfulTitle(string title)
        => title.Length is >= 2 and <= 160
            && !ContainsAny(title, ["years of experience", "required qualifications", "preferred qualifications", "responsibilities", "what you'll do", "about the role", "job description"]);

    private static bool HasMeaningfulText(string text)
        => text.Length >= 20;

    private static bool ContainsCanadaSignal(string text)
        => ContainsAny(text, ["canada", "ontario", "alberta", "british columbia", "toronto", "welland", "vancouver", "montreal", "canadian"]);

    private static bool ContainsUsOnlySignal(string text)
        => ContainsAny(text, ["united states", "usa", "new york", "san francisco", "seattle", "chicago", "boston"]);

    private static CategoryOutcome Available(
        string name,
        int completenessWeight,
        int score,
        bool isCriticalEligibilityUnknown = false)
        => new(name, score, 0, completenessWeight, 1m, false, isCriticalEligibilityUnknown);

    private static CategoryOutcome Missing(
        string name,
        int completenessWeight,
        int positivePotential,
        bool isCriticalEligibilityUnknown = false,
        decimal availabilityFraction = 0m)
        => new(name, 0, positivePotential, completenessWeight, availabilityFraction, true, isCriticalEligibilityUnknown);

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

    private sealed record CategoryOutcome(
        string Name,
        int Score,
        int PositivePotential,
        int CompletenessWeight,
        decimal AvailabilityFraction,
        bool IsMissing,
        bool IsCriticalEligibilityUnknown);

    [GeneratedRegex(@"(?<currency>CAD|\$CAD|USD|\$|EUR)\s*(?<min>\d{2,3})(?<mink>\d{3})?\s*(?<suffix>k|000)?(?:\s*(?:-|to)\s*(?<max>\d{2,3})(?<maxk>\d{3})?\s*(?<suffix2>k|000)?)?", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
    private static partial Regex CompensationRegex();
}
