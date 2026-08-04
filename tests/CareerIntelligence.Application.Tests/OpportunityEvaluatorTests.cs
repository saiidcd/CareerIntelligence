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
    public void Complete_strong_role_is_apply_without_provisional_flag()
    {
        var opportunity = CreateOpportunity(
            "Director of Engineering",
            "Remote anywhere in Canada. Lead multiple teams in a healthcare technology SaaS company.",
            locationText: "Toronto, Ontario, Canada",
            workArrangement: WorkArrangement.Remote,
            remotePolicyText: "Remote anywhere in Canada",
            compensationText: "CAD 210000 - 240000 base",
            minimumBaseSalary: 210000,
            maximumBaseSalary: 240000,
            compensationCurrency: "CAD",
            responsibilitiesText: "Lead multiple teams, set engineering strategy, and partner cross-functionally across product and design.",
            requiredQualificationsText: "Experience in healthcare technology, SaaS, analytics, data platform, enterprise architecture, and hiring and coaching.",
            preferredQualificationsText: "Developer productivity and workflow automation experience.");

        var evaluation = Evaluate(opportunity, DateTimeOffset.UtcNow, EvaluationTrigger.InitialSubmission);

        evaluation.Recommendation.Should().Be(Recommendation.Apply);
        evaluation.ObservedScore.Should().BeInRange(80, 100);
        evaluation.PotentialScore.Should().Be(evaluation.ObservedScore);
        evaluation.EvidenceCompletenessPercent.Should().Be(100);
        evaluation.CompletenessStatus.Should().Be(EvaluationCompletenessStatus.Complete);
        evaluation.IsProvisional.Should().BeFalse();
        evaluation.Findings.Should().Contain(x => x.Category == "Compensation" && x.Type == FindingType.Strength);
    }

    [Fact]
    public void Missing_compensation_creates_unknown_finding_without_negative_impact()
    {
        var opportunity = CreateOpportunity(
            "Senior Engineering Manager",
            "Remote across Canada. Lead multiple teams across a data platform and analytics organization.",
            locationText: "Canada",
            workArrangement: WorkArrangement.Remote,
            remotePolicyText: "Remote across Canada",
            responsibilitiesText: "Lead multiple teams across a data platform and analytics organization and set technical strategy.",
            requiredQualificationsText: "Distributed systems, enterprise software, and people leadership experience.");

        var evaluation = Evaluate(opportunity, DateTimeOffset.UtcNow, EvaluationTrigger.InitialSubmission);

        evaluation.Findings.Should().ContainSingle(x => x.Category == "Compensation" && x.Type == FindingType.Unknown && x.ScoreImpact == 0);
        evaluation.Findings.Should().NotContain(x => x.Category == "Compensation" && x.Type == FindingType.Concern);
        evaluation.EvidenceCompletenessPercent.Should().BeLessThan(100);
    }

    [Fact]
    public void Missing_required_qualifications_lowers_completeness_without_creating_mismatch()
    {
        var opportunity = CreateOpportunity(
            "Director of Engineering",
            "Remote anywhere in Canada. Lead multiple teams in healthcare SaaS.",
            locationText: "Toronto, Ontario, Canada",
            workArrangement: WorkArrangement.Remote,
            remotePolicyText: "Remote anywhere in Canada",
            compensationText: "CAD 210000 - 240000 base",
            minimumBaseSalary: 210000,
            maximumBaseSalary: 240000,
            compensationCurrency: "CAD",
            responsibilitiesText: "Lead multiple teams and own engineering strategy.");

        var evaluation = Evaluate(opportunity, DateTimeOffset.UtcNow, EvaluationTrigger.InitialSubmission);

        evaluation.Findings.Should().Contain(x => x.Category == "Required Qualifications" && x.Type == FindingType.Unknown && x.ScoreImpact == 0);
        evaluation.Findings.Should().NotContain(x => x.Category == "Required Qualifications" && x.Type == FindingType.Concern);
        evaluation.EvidenceCompletenessPercent.Should().BeLessThan(100);
    }

    [Fact]
    public void Missing_responsibilities_lowers_completeness()
    {
        var opportunity = CreateOpportunity(
            "Director of Engineering",
            "Remote anywhere in Canada. Healthcare SaaS platform role.",
            locationText: "Toronto, Ontario, Canada",
            workArrangement: WorkArrangement.Remote,
            remotePolicyText: "Remote anywhere in Canada",
            compensationText: "CAD 210000 - 240000 base",
            minimumBaseSalary: 210000,
            maximumBaseSalary: 240000,
            compensationCurrency: "CAD",
            requiredQualificationsText: "Healthcare technology, SaaS, analytics, and people leadership experience.");

        var evaluation = Evaluate(opportunity, DateTimeOffset.UtcNow, EvaluationTrigger.InitialSubmission);

        evaluation.Findings.Should().Contain(x => x.Category == "Responsibilities" && x.Type == FindingType.Unknown);
        evaluation.EvidenceCompletenessPercent.Should().BeLessThan(100);
    }

    [Fact]
    public void Missing_remote_status_blocks_apply_for_remote_only_profile()
    {
        var opportunity = CreateOpportunity(
            "Director of Engineering",
            "Leadership role in healthcare SaaS with strong qualifications.",
            locationText: "Toronto, Ontario, Canada",
            compensationText: "CAD 210000 - 240000 base",
            minimumBaseSalary: 210000,
            maximumBaseSalary: 240000,
            compensationCurrency: "CAD",
            responsibilitiesText: "Lead multiple teams and set engineering strategy.",
            requiredQualificationsText: "Healthcare technology, SaaS, analytics, data platform, and hiring leadership.");

        var evaluation = Evaluate(opportunity, DateTimeOffset.UtcNow, EvaluationTrigger.InitialSubmission);

        evaluation.ObservedScore.Should().BeGreaterThanOrEqualTo(80);
        evaluation.Recommendation.Should().Be(Recommendation.Review);
        evaluation.IsProvisional.Should().BeTrue();
        evaluation.Findings.Should().Contain(x => x.Category == "Work Arrangement" && x.Type == FindingType.Unknown);
    }

    [Fact]
    public void Observed_review_score_with_apply_level_potential_stays_review_and_provisional()
    {
        var opportunity = CreateOpportunity(
            "Senior Engineering Manager",
            "Leadership role in healthcare SaaS.",
            locationText: null,
            workArrangement: WorkArrangement.Remote,
            remotePolicyText: "Remote role",
            responsibilitiesText: "Performance management and hiring and coaching.");

        var evaluation = Evaluate(opportunity, DateTimeOffset.UtcNow, EvaluationTrigger.InitialSubmission);

        evaluation.ObservedScore.Should().BeInRange(65, 79);
        evaluation.PotentialScore.Should().BeGreaterThanOrEqualTo(80);
        evaluation.Recommendation.Should().Be(Recommendation.Review);
        evaluation.IsProvisional.Should().BeTrue();
    }

    [Fact]
    public void Low_observed_score_with_high_potential_becomes_investigate_instead_of_skip()
    {
        var opportunity = CreateOpportunity(
            "Software Engineer",
            "Implementation role.",
            workArrangement: WorkArrangement.Unknown);

        var evaluation = Evaluate(opportunity, DateTimeOffset.UtcNow, EvaluationTrigger.InitialSubmission);

        evaluation.ObservedScore.Should().BeLessThan(45);
        evaluation.PotentialScore.Should().BeGreaterThanOrEqualTo(65);
        evaluation.Recommendation.Should().Be(Recommendation.Investigate);
        evaluation.IsProvisional.Should().BeTrue();
    }

    [Fact]
    public void Confirmed_hard_exclusion_still_forces_skip()
    {
        var opportunity = CreateOpportunity(
            "Director of Engineering",
            "Remote. Director of Engineering for a SaaS platform. US residents only. Must reside in the United States.",
            locationText: "United States",
            workArrangement: WorkArrangement.Remote,
            remotePolicyText: "US residents only",
            responsibilitiesText: "Lead multiple teams.",
            requiredQualificationsText: "SaaS leadership experience.");

        var evaluation = Evaluate(opportunity, DateTimeOffset.UtcNow, EvaluationTrigger.InitialSubmission);

        evaluation.Recommendation.Should().Be(Recommendation.Skip);
        evaluation.Findings.Should().Contain(x => x.Type == FindingType.Exclusion);
    }

    [Fact]
    public void Potential_score_never_falls_below_observed_score()
    {
        var opportunity = CreateOpportunity(
            "Director of SRE",
            "Remote in Canada. Own site reliability engineering, Kubernetes, and low-level infrastructure across the platform.",
            locationText: "Canada",
            workArrangement: WorkArrangement.Remote,
            remotePolicyText: "Remote in Canada",
            compensationText: "CAD 190000 - 220000",
            minimumBaseSalary: 190000,
            maximumBaseSalary: 220000,
            compensationCurrency: "CAD",
            responsibilitiesText: "Own site reliability engineering and platform operations.",
            requiredQualificationsText: "SRE, Kubernetes, and low-level infrastructure expertise.");

        var evaluation = Evaluate(opportunity, DateTimeOffset.UtcNow, EvaluationTrigger.InitialSubmission);

        evaluation.PotentialScore.Should().BeGreaterThanOrEqualTo(evaluation.ObservedScore);
    }

    [Fact]
    public void Potential_score_is_clamped_at_100()
    {
        var opportunity = CreateOpportunity(
            "Director of Engineering",
            "Leadership role in healthcare SaaS.",
            locationText: "Toronto, Ontario, Canada",
            workArrangement: WorkArrangement.Remote,
            remotePolicyText: "Remote anywhere in Canada",
            compensationText: "CAD 210000 - 240000 base",
            minimumBaseSalary: 210000,
            maximumBaseSalary: 240000,
            compensationCurrency: "CAD",
            responsibilitiesText: "Lead multiple teams and set engineering strategy.");

        var evaluation = Evaluate(opportunity, DateTimeOffset.UtcNow, EvaluationTrigger.InitialSubmission);

        evaluation.PotentialScore.Should().BeLessThanOrEqualTo(100);
    }

    [Fact]
    public void Missing_optional_preferred_qualifications_has_small_completeness_effect()
    {
        var opportunity = CreateOpportunity(
            "Director of Engineering",
            "Leadership role in healthcare SaaS.",
            locationText: "Toronto, Ontario, Canada",
            workArrangement: WorkArrangement.Remote,
            remotePolicyText: "Remote anywhere in Canada",
            compensationText: "CAD 210000 - 240000 base",
            minimumBaseSalary: 210000,
            maximumBaseSalary: 240000,
            compensationCurrency: "CAD",
            responsibilitiesText: "Lead multiple teams and set engineering strategy.",
            requiredQualificationsText: "Healthcare technology, SaaS, analytics, data platform, and hiring leadership experience.");

        var evaluation = Evaluate(opportunity, DateTimeOffset.UtcNow, EvaluationTrigger.InitialSubmission);

        evaluation.EvidenceCompletenessPercent.Should().Be(95);
        evaluation.CompletenessStatus.Should().Be(EvaluationCompletenessStatus.Complete);
    }

    [Fact]
    public void Unknown_currency_with_valid_amounts_is_treated_as_partially_available_compensation()
    {
        var opportunity = CreateOpportunity(
            "Director of Engineering",
            "Leadership role in healthcare SaaS.",
            locationText: "Toronto, Ontario, Canada",
            workArrangement: WorkArrangement.Remote,
            remotePolicyText: "Remote anywhere in Canada",
            compensationText: "$210000 - $240000 base",
            minimumBaseSalary: 210000,
            maximumBaseSalary: 240000,
            compensationCurrency: null,
            responsibilitiesText: "Lead multiple teams and set engineering strategy.",
            requiredQualificationsText: "Healthcare technology, SaaS, analytics, data platform, and hiring leadership experience.",
            preferredQualificationsText: "Developer productivity experience.");

        var evaluation = Evaluate(opportunity, DateTimeOffset.UtcNow, EvaluationTrigger.InitialSubmission);

        evaluation.Findings.Should().Contain(x => x.Category == "Compensation" && x.Type == FindingType.Unknown);
        evaluation.EvidenceCompletenessPercent.Should().BeInRange(90, 99);
    }

    [Fact]
    public void Deterministic_v4_is_used_for_new_evaluations()
    {
        var opportunity = CreateOpportunity(
            "Director of Engineering",
            "Leadership role in healthcare SaaS.",
            locationText: "Toronto, Ontario, Canada",
            workArrangement: WorkArrangement.Remote,
            remotePolicyText: "Remote anywhere in Canada",
            compensationText: "CAD 210000 - 240000 base",
            minimumBaseSalary: 210000,
            maximumBaseSalary: 240000,
            compensationCurrency: "CAD",
            responsibilitiesText: "Lead multiple teams and set engineering strategy.",
            requiredQualificationsText: "Healthcare technology, SaaS, analytics, data platform, and hiring leadership experience.");

        var evaluation = Evaluate(opportunity, DateTimeOffset.UtcNow, EvaluationTrigger.InitialSubmission);

        evaluation.EvaluatorVersion.Should().Be(DeterministicOpportunityEvaluator.CurrentEvaluatorVersion);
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
    public async Task Submit_trims_overlong_remote_policy_and_compensation_text_before_save()
    {
        var now = new DateTimeOffset(2026, 08, 04, 12, 0, 0, TimeSpan.Zero);
        var store = new FakeOpportunityStore();
        var service = new SubmitOpportunityService(store, new FakeCareerProfileStore(_profile), _evaluator, new FakeSystemClock(now));
        var longRemote = new string('r', 1500);
        var longCompensation = new string('c', 1500);

        var result = await service.SubmitAsync(
            new SubmitOpportunityRequest(
                "Acme",
                "Director of Engineering",
                new string('x', 120),
                "Remote",
                null,
                WorkArrangement.Remote,
                EmploymentType.Unknown,
                longRemote,
                longCompensation),
            CancellationToken.None);

        result.IsDuplicate.Should().BeFalse();
        store.Added.Should().NotBeNull();
        store.Added!.RemotePolicyText.Should().HaveLength(1200);
        store.Added.RemotePolicyText.Should().Be(longRemote[..1200]);
        store.Added.CompensationText.Should().HaveLength(1200);
        store.Added.CompensationText.Should().Be(longCompensation[..1200]);
    }

    [Fact]
    public async Task Edit_creates_new_evaluation_for_meaningful_change_and_preserves_history()
    {
        var originalTimestamp = new DateTimeOffset(2026, 07, 24, 9, 0, 0, TimeSpan.Zero);
        var updatedTimestamp = originalTimestamp.AddDays(1);
        var opportunity = CreateOpportunity("Director of Engineering", new string('x', 120), submittedAt: originalTimestamp);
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
        var opportunity = CreateOpportunity("Director of Engineering", new string('x', 120), submittedAt: originalTimestamp);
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
        var opportunity = CreateOpportunity("Director of Engineering", new string('x', 120), submittedAt: originalTimestamp);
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

    private static Opportunity CreateOpportunity(
        string title,
        string posting,
        string? locationText = "Remote",
        string? sourceUrl = null,
        WorkArrangement workArrangement = WorkArrangement.Unknown,
        string? remotePolicyText = null,
        string? compensationText = null,
        decimal? minimumBaseSalary = null,
        decimal? maximumBaseSalary = null,
        string? compensationCurrency = null,
        string? responsibilitiesText = null,
        string? requiredQualificationsText = null,
        string? preferredQualificationsText = null,
        DateTimeOffset? submittedAt = null)
        => new(
            Guid.NewGuid(),
            new OpportunityDetailsInput(
                "Acme",
                title,
                posting.PadRight(120, '.'),
                locationText,
                sourceUrl,
                workArrangement,
                remotePolicyText,
                compensationText,
                minimumBaseSalary,
                maximumBaseSalary,
                compensationCurrency,
                responsibilitiesText,
                requiredQualificationsText,
                preferredQualificationsText,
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
