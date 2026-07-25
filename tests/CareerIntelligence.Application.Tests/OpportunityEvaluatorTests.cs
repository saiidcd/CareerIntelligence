using CareerIntelligence.Application.Abstractions;
using CareerIntelligence.Application.Opportunities;
using CareerIntelligence.Domain;
using FluentAssertions;

namespace CareerIntelligence.Application.Tests;

public sealed class OpportunityEvaluatorTests
{
    private readonly DeterministicOpportunityEvaluator _evaluator = new();
    private readonly CareerProfile _profile = CreateProfile();

    [Fact]
    public void Strong_director_healthcare_saas_role_is_apply()
    {
        var opportunity = CreateOpportunity(
            "Director of Engineering",
            "Remote anywhere in Canada. Lead multiple teams in a healthcare technology SaaS company. Own engineering strategy, hiring and coaching, analytics, data platform, enterprise architecture. CAD 210000 - 240000 base.");

        var evaluation = Evaluate(opportunity, DateTimeOffset.UtcNow, EvaluationTrigger.InitialSubmission);

        evaluation.Recommendation.Should().Be(Recommendation.Apply);
        evaluation.TotalScore.Should().BeInRange(80, 100);
        evaluation.Findings.Should().Contain(x => x.Category == "Compensation" && x.Type == FindingType.Strength);
    }

    [Fact]
    public void Senior_manager_data_platform_role_without_salary_is_review_or_apply_with_comp_unknown()
    {
        var opportunity = CreateOpportunity(
            "Senior Engineering Manager",
            "Remote. Lead multiple teams across a data platform and analytics organization. Build distributed systems and technical strategy for enterprise software.");

        var evaluation = Evaluate(opportunity, DateTimeOffset.UtcNow, EvaluationTrigger.InitialSubmission);

        evaluation.Recommendation.Should().BeOneOf(Recommendation.Review, Recommendation.Apply);
        evaluation.Findings.Should().Contain(x => x.Category == "Compensation" && x.Type == FindingType.Unknown);
    }

    [Fact]
    public void Staff_engineer_role_scores_low()
    {
        var opportunity = CreateOpportunity(
            "Staff Software Engineer",
            "Remote in Canada. Individual contributor role focused on hands-on coding and daily implementation.");

        var evaluation = Evaluate(opportunity, DateTimeOffset.UtcNow, EvaluationTrigger.InitialSubmission);

        evaluation.Recommendation.Should().BeOneOf(Recommendation.Skip, Recommendation.Investigate);
        evaluation.TotalScore.Should().BeInRange(0, 50);
    }

    [Fact]
    public void Director_of_sre_role_gets_infrastructure_concerns()
    {
        var opportunity = CreateOpportunity(
            "Director of SRE",
            "Remote in Canada. Own site reliability engineering, Kubernetes, and low-level infrastructure across the platform.");

        var evaluation = Evaluate(opportunity, DateTimeOffset.UtcNow, EvaluationTrigger.InitialSubmission);

        evaluation.Findings.Should().Contain(x => x.Type == FindingType.Concern && (x.Category == "Capability" || x.Category == "Negative Indicators"));
        evaluation.TotalScore.Should().BeLessThan(70);
    }

    [Fact]
    public void Us_only_director_role_forces_skip()
    {
        var opportunity = CreateOpportunity(
            "Director of Engineering",
            "Remote. Director of Engineering for a SaaS platform. US residents only. Must reside in the United States.");

        var evaluation = Evaluate(opportunity, DateTimeOffset.UtcNow, EvaluationTrigger.InitialSubmission);

        evaluation.Recommendation.Should().Be(Recommendation.Skip);
        evaluation.Findings.Should().Contain(x => x.Type == FindingType.Exclusion);
    }

    [Fact]
    public void Remote_role_with_unclear_canadian_eligibility_adds_location_unknown()
    {
        var opportunity = CreateOpportunity(
            "Director of Engineering",
            "Remote role for a SaaS platform. Lead multiple teams and delivery predictability.");

        var evaluation = Evaluate(opportunity, DateTimeOffset.UtcNow, EvaluationTrigger.InitialSubmission);

        evaluation.Findings.Should().Contain(x => x.Category == "Location" && x.Type == FindingType.Unknown);
    }

    [Fact]
    public async Task Duplicate_posting_returns_existing_opportunity()
    {
        var store = new FakeOpportunityStore();
        var existing = CreateOpportunity("Director of Engineering", new string('x', 120));
        store.ExistingByHash = existing;
        var service = new SubmitOpportunityService(store, new FakeCareerProfileStore(_profile), _evaluator, new FakeSystemClock(DateTimeOffset.UtcNow));

        var result = await service.SubmitAsync(
            new SubmitOpportunityRequest(existing.CompanyName, existing.Title, existing.RawPostingText, existing.LocationText, existing.SourceUrl),
            CancellationToken.None);

        result.IsDuplicate.Should().BeTrue();
        result.OpportunityId.Should().Be(existing.Id);
    }

    [Fact]
    public async Task Submit_uses_clock_and_creates_initial_evaluation()
    {
        var now = new DateTimeOffset(2026, 07, 25, 12, 0, 0, TimeSpan.Zero);
        var store = new FakeOpportunityStore();
        var service = new SubmitOpportunityService(store, new FakeCareerProfileStore(_profile), _evaluator, new FakeSystemClock(now));

        var result = await service.SubmitAsync(
            new SubmitOpportunityRequest("Acme", "Director of Engineering", new string('x', 120), "Remote", "https://example.com/jobs/1"),
            CancellationToken.None);

        result.IsDuplicate.Should().BeFalse();
        store.Added.Should().NotBeNull();
        store.Added!.SubmittedAt.Should().Be(now);
        store.Added.CurrentEvaluation.Should().NotBeNull();
        store.Added.CurrentEvaluation!.EvaluatedAt.Should().Be(now);
        store.Added.CurrentEvaluation.Trigger.Should().Be(EvaluationTrigger.InitialSubmission);
        store.Added.CurrentEvaluation.EvaluatorVersion.Should().Be(DeterministicOpportunityEvaluator.CurrentEvaluatorVersion);
    }

    [Fact]
    public async Task Edit_creates_new_evaluation_for_meaningful_change_and_preserves_history()
    {
        var originalTimestamp = new DateTimeOffset(2026, 07, 24, 9, 0, 0, TimeSpan.Zero);
        var updatedTimestamp = originalTimestamp.AddDays(1);
        var opportunity = CreateOpportunity("Director of Engineering", new string('x', 120), originalTimestamp);
        opportunity.AttachEvaluation(Evaluate(opportunity, originalTimestamp, EvaluationTrigger.InitialSubmission));

        var store = new FakeOpportunityStore { ExistingById = opportunity };
        var service = new EditOpportunityService(store, new FakeCareerProfileStore(_profile), _evaluator, new FakeSystemClock(updatedTimestamp));

        var result = await service.EditAsync(
            opportunity.Id,
            new EditOpportunityRequest(opportunity.CompanyName, "Senior Director of Engineering", new string('y', 120), opportunity.LocationText, opportunity.SourceUrl),
            CancellationToken.None);

        result.Outcome.Should().Be(EditOpportunityOutcome.Success);
        result.ReevaluationCreated.Should().BeTrue();
        opportunity.Evaluations.Should().HaveCount(2);
        store.TrackedNewEvaluations.Should().ContainSingle();
        opportunity.CurrentEvaluation.Should().NotBeNull();
        opportunity.CurrentEvaluation!.Trigger.Should().Be(EvaluationTrigger.OpportunityEdited);
        opportunity.CurrentEvaluation.EvaluatedAt.Should().Be(updatedTimestamp);
        opportunity.UpdatedAt.Should().Be(updatedTimestamp);
    }

    [Fact]
    public async Task Edit_only_source_url_change_does_not_create_new_evaluation()
    {
        var originalTimestamp = new DateTimeOffset(2026, 07, 24, 9, 0, 0, TimeSpan.Zero);
        var opportunity = CreateOpportunity("Director of Engineering", new string('x', 120), originalTimestamp);
        var originalEvaluation = Evaluate(opportunity, originalTimestamp, EvaluationTrigger.InitialSubmission);
        opportunity.AttachEvaluation(originalEvaluation);

        var store = new FakeOpportunityStore { ExistingById = opportunity };
        var service = new EditOpportunityService(store, new FakeCareerProfileStore(_profile), _evaluator, new FakeSystemClock(originalTimestamp.AddHours(3)));

        var result = await service.EditAsync(
            opportunity.Id,
            new EditOpportunityRequest(opportunity.CompanyName, opportunity.Title, opportunity.RawPostingText, opportunity.LocationText, "https://example.com/updated"),
            CancellationToken.None);

        result.Outcome.Should().Be(EditOpportunityOutcome.Success);
        result.ReevaluationCreated.Should().BeFalse();
        opportunity.Evaluations.Should().ContainSingle();
        opportunity.CurrentEvaluation.Should().Be(originalEvaluation);
        opportunity.SourceUrl.Should().Be("https://example.com/updated");
    }

    [Fact]
    public async Task Edit_duplicate_other_opportunity_returns_duplicate()
    {
        var opportunity = CreateOpportunity("Director of Engineering", new string('x', 120));
        var store = new FakeOpportunityStore
        {
            ExistingById = opportunity,
            ExistingOtherByHash = CreateOpportunity("Director of Engineering", new string('y', 120))
        };
        var service = new EditOpportunityService(store, new FakeCareerProfileStore(_profile), _evaluator, new FakeSystemClock(DateTimeOffset.UtcNow));

        var result = await service.EditAsync(
            opportunity.Id,
            new EditOpportunityRequest("Other Co", "Other Title", new string('z', 120), "Remote", null),
            CancellationToken.None);

        result.Outcome.Should().Be(EditOpportunityOutcome.Duplicate);
        result.ReevaluationCreated.Should().BeFalse();
    }

    [Fact]
    public async Task Edit_same_hash_on_same_opportunity_succeeds()
    {
        var opportunity = CreateOpportunity("Director of Engineering", new string('x', 120));
        opportunity.AttachEvaluation(Evaluate(opportunity, DateTimeOffset.UtcNow.AddHours(-1), EvaluationTrigger.InitialSubmission));

        var store = new FakeOpportunityStore { ExistingById = opportunity };
        var service = new EditOpportunityService(store, new FakeCareerProfileStore(_profile), _evaluator, new FakeSystemClock(DateTimeOffset.UtcNow));

        var result = await service.EditAsync(
            opportunity.Id,
            new EditOpportunityRequest(" Acme ", " Director of Engineering ", opportunity.RawPostingText, opportunity.LocationText, opportunity.SourceUrl),
            CancellationToken.None);

        result.Outcome.Should().Be(EditOpportunityOutcome.Success);
    }

    [Fact]
    public async Task Reevaluate_adds_manual_history_entry_and_makes_it_current()
    {
        var originalTimestamp = new DateTimeOffset(2026, 07, 24, 9, 0, 0, TimeSpan.Zero);
        var manualTimestamp = originalTimestamp.AddDays(1);
        var opportunity = CreateOpportunity("Director of Engineering", new string('x', 120), originalTimestamp);
        opportunity.AttachEvaluation(Evaluate(opportunity, originalTimestamp, EvaluationTrigger.InitialSubmission));

        var store = new FakeOpportunityStore { ExistingById = opportunity };
        var service = new ReevaluateOpportunityService(store, new FakeCareerProfileStore(_profile), _evaluator, new FakeSystemClock(manualTimestamp));

        var result = await service.ReevaluateAsync(opportunity.Id, CancellationToken.None);

        result.Outcome.Should().Be(ReevaluateOpportunityOutcome.Success);
        opportunity.Evaluations.Should().HaveCount(2);
        store.TrackedNewEvaluations.Should().ContainSingle();
        opportunity.CurrentEvaluation.Should().NotBeNull();
        opportunity.CurrentEvaluation!.Trigger.Should().Be(EvaluationTrigger.ManualReevaluation);
        opportunity.CurrentEvaluation.EvaluatedAt.Should().Be(manualTimestamp);
    }

    [Fact]
    public async Task Reevaluate_missing_opportunity_returns_not_found()
    {
        var service = new ReevaluateOpportunityService(
            new FakeOpportunityStore(),
            new FakeCareerProfileStore(_profile),
            _evaluator,
            new FakeSystemClock(DateTimeOffset.UtcNow));

        var result = await service.ReevaluateAsync(Guid.NewGuid(), CancellationToken.None);

        result.Outcome.Should().Be(ReevaluateOpportunityOutcome.NotFound);
    }

    private JobEvaluation Evaluate(Opportunity opportunity, DateTimeOffset evaluatedAt, EvaluationTrigger trigger)
        => _evaluator.Evaluate(
            opportunity,
            _profile,
            evaluatedAt,
            trigger,
            DeterministicOpportunityEvaluator.CurrentEvaluatorVersion);

    private static Opportunity CreateOpportunity(string title, string posting, DateTimeOffset? submittedAt = null)
        => new(
            Guid.NewGuid(),
            new OpportunityDetailsInput(
                "Acme",
                title,
                posting.PadRight(120, '.'),
                "Remote",
                null,
                WorkArrangement.Unknown,
                null,
                null,
                null,
                null,
                null,
                null,
                null,
                null,
                OpportunityContentHasher.ComputeHash("Acme", title, posting.PadRight(120, '.'))),
            submittedAt ?? DateTimeOffset.UtcNow);

    private static CareerProfile CreateProfile()
    {
        var profileId = Guid.NewGuid();
        var keywords = new List<ProfileKeyword>();

        foreach (var phrase in new[]
        {
            "Director of Engineering", "Engineering Director", "Senior Engineering Manager", "Head of Engineering",
            "Director of Software Engineering", "Director of Platform Engineering", "Director of Data Engineering", "VP Engineering"
        })
        {
            keywords.Add(new ProfileKeyword(Guid.NewGuid(), profileId, phrase, KeywordCategory.TargetTitle, 4));
        }

        foreach (var phrase in new[]
        {
            "lead multiple teams", "manages managers", "engineering organization", "organizational leadership",
            "people managers", "team of teams", "hiring and coaching", "performance management", "engineering strategy",
            "cross-functional leadership", "delivery predictability", "organizational scaling"
        })
        {
            keywords.Add(new ProfileKeyword(Guid.NewGuid(), profileId, phrase, KeywordCategory.Leadership, 4));
        }

        foreach (var phrase in new[]
        {
            "SaaS", "enterprise software", "healthcare technology", "healthtech", "fintech",
            "data platform", "analytics", "business intelligence", "workflow automation", "developer productivity"
        })
        {
            keywords.Add(new ProfileKeyword(Guid.NewGuid(), profileId, phrase, KeywordCategory.PreferredDomain, 3));
        }

        foreach (var phrase in new[]
        {
            "data engineering", "ETL", "OLAP", "distributed systems", "platform modernization",
            "cloud migration", "application modernization", "data security", "enterprise architecture",
            "AI-enabled development", "software development lifecycle", "engineering operations", "technical strategy"
        })
        {
            keywords.Add(new ProfileKeyword(Guid.NewGuid(), profileId, phrase, KeywordCategory.PreferredCapability, 3));
        }

        foreach (var phrase in new[]
        {
            "site reliability engineering", "SRE", "Kubernetes", "network infrastructure", "low-level infrastructure",
            "machine learning research", "data science research", "individual contributor", "hands-on coding role", "player-coach"
        })
        {
            keywords.Add(new ProfileKeyword(Guid.NewGuid(), profileId, phrase, KeywordCategory.NegativeCapability, 3));
        }

        foreach (var phrase in new[]
        {
            "unpaid", "volunteer", "internship", "commission only", "must reside in the United States",
            "US residents only", "no Canadian applicants", "on-site five days", "onsite five days"
        })
        {
            keywords.Add(new ProfileKeyword(Guid.NewGuid(), profileId, phrase, KeywordCategory.HardExclusion, 10));
        }

        return new CareerProfile(profileId, 1, "Saiid - Engineering Leadership", 180000m, "CAD", true, "Canada", keywords);
    }

    private sealed class FakeCareerProfileStore(CareerProfile profile) : ICareerProfileStore
    {
        public Task<CareerProfile> GetActiveAsync(CancellationToken cancellationToken) => Task.FromResult(profile);
    }

    private sealed class FakeOpportunityStore : IOpportunityStore
    {
        public Opportunity? ExistingByHash { get; set; }
        public Opportunity? ExistingOtherByHash { get; set; }
        public Opportunity? ExistingById { get; set; }
        public Opportunity? Added { get; private set; }
        public List<JobEvaluation> TrackedNewEvaluations { get; } = [];

        public Task AddAsync(Opportunity opportunity, CancellationToken cancellationToken)
        {
            Added = opportunity;
            ExistingById = opportunity;
            return Task.CompletedTask;
        }
        public void TrackNewEvaluation(JobEvaluation evaluation) => TrackedNewEvaluations.Add(evaluation);
        public Task<IApplicationTransaction> BeginTransactionAsync(CancellationToken cancellationToken) => Task.FromResult<IApplicationTransaction>(new FakeTransaction());
        public Task<Opportunity?> FindByContentHashAsync(string contentHash, CancellationToken cancellationToken) => Task.FromResult(ExistingByHash);
        public Task<Opportunity?> FindOtherByContentHashAsync(Guid opportunityId, string contentHash, CancellationToken cancellationToken) => Task.FromResult(ExistingOtherByHash);
        public Task<IReadOnlyList<OpportunitySummaryDto>> GetAllSummariesAsync(CancellationToken cancellationToken) => Task.FromResult<IReadOnlyList<OpportunitySummaryDto>>([]);
        public Task<OpportunityDetailsDto?> GetDetailsAsync(Guid id, CancellationToken cancellationToken) => Task.FromResult<OpportunityDetailsDto?>(null);
        public Task<Opportunity?> GetByIdAsync(Guid id, CancellationToken cancellationToken) => Task.FromResult(ExistingById?.Id == id ? ExistingById : null);
        public Task SaveChangesAsync(CancellationToken cancellationToken) => Task.CompletedTask;
    }

    private sealed class FakeTransaction : IApplicationTransaction
    {
        public Task CommitAsync(CancellationToken cancellationToken) => Task.CompletedTask;
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    private sealed class FakeSystemClock(DateTimeOffset utcNow) : ISystemClock
    {
        public DateTimeOffset UtcNow { get; } = utcNow;
    }
}
