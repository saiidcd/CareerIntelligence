using CareerIntelligence.Domain;

namespace CareerIntelligence.Infrastructure.Persistence;

public static class CareerProfileSeed
{
    public const string ProfileName = "Saiid - Engineering Leadership";
    public const int ProfileVersion = 1;

    public static CareerProfile Create()
    {
        var profileId = Guid.Parse("C4A5FCA8-7EA3-43A4-9CDE-DFE7CDEAF001");
        return new CareerProfile(
            profileId,
            ProfileVersion,
            ProfileName,
            180000m,
            "CAD",
            true,
            "Canada",
            CreateKeywords(profileId));
    }

    private static IEnumerable<ProfileKeyword> CreateKeywords(Guid profileId)
    {
        foreach (var phrase in new[]
        {
            "Director of Engineering", "Engineering Director", "Senior Engineering Manager", "Head of Engineering",
            "Director of Software Engineering", "Director of Platform Engineering", "Director of Data Engineering", "VP Engineering"
        })
        {
            yield return new ProfileKeyword(Guid.NewGuid(), profileId, phrase, KeywordCategory.TargetTitle, 4);
        }

        foreach (var phrase in new[]
        {
            "lead multiple teams", "manages managers", "engineering organization", "organizational leadership",
            "people managers", "team of teams", "hiring and coaching", "performance management", "engineering strategy",
            "cross-functional leadership", "delivery predictability", "organizational scaling"
        })
        {
            yield return new ProfileKeyword(Guid.NewGuid(), profileId, phrase, KeywordCategory.Leadership, 4);
        }

        foreach (var phrase in new[]
        {
            "SaaS", "enterprise software", "healthcare technology", "healthtech", "fintech",
            "data platform", "analytics", "business intelligence", "workflow automation", "developer productivity"
        })
        {
            yield return new ProfileKeyword(Guid.NewGuid(), profileId, phrase, KeywordCategory.PreferredDomain, 3);
        }

        foreach (var phrase in new[]
        {
            "data engineering", "ETL", "OLAP", "distributed systems", "platform modernization",
            "cloud migration", "application modernization", "data security", "enterprise architecture",
            "AI-enabled development", "software development lifecycle", "engineering operations", "technical strategy"
        })
        {
            yield return new ProfileKeyword(Guid.NewGuid(), profileId, phrase, KeywordCategory.PreferredCapability, 3);
        }

        foreach (var phrase in new[]
        {
            "site reliability engineering", "SRE", "Kubernetes", "network infrastructure", "low-level infrastructure",
            "machine learning research", "data science research", "individual contributor", "hands-on coding role", "player-coach"
        })
        {
            yield return new ProfileKeyword(Guid.NewGuid(), profileId, phrase, KeywordCategory.NegativeCapability, 3);
        }

        foreach (var phrase in new[]
        {
            "unpaid", "volunteer", "internship", "commission only", "must reside in the United States",
            "US residents only", "no Canadian applicants", "on-site five days", "onsite five days"
        })
        {
            yield return new ProfileKeyword(Guid.NewGuid(), profileId, phrase, KeywordCategory.HardExclusion, 10);
        }
    }
}
