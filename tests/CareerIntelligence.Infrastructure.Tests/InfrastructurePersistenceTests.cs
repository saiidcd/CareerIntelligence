using CareerIntelligence.Application.Abstractions;
using CareerIntelligence.Application.JobApplications;
using CareerIntelligence.Application.Opportunities;
using CareerIntelligence.Domain;
using CareerIntelligence.Infrastructure.Persistence;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace CareerIntelligence.Infrastructure.Tests;

public sealed class InfrastructurePersistenceTests : IDisposable
{
    private const string LegacyEvaluatorVersion = "deterministic-v1";

    private readonly SqliteConnection _connection;
    private readonly DbContextOptions<CareerIntelligenceDbContext> _options;

    public InfrastructurePersistenceTests()
    {
        _connection = new SqliteConnection("Data Source=:memory:");
        _connection.Open();
        _options = new DbContextOptionsBuilder<CareerIntelligenceDbContext>()
            .UseSqlite(_connection)
            .Options;
    }

    [Fact]
    public async Task Opportunity_and_evaluation_persist()
    {
        await using var db = CreateContext();
        await db.Database.MigrateAsync();

        var opportunity = CreateOpportunity();
        opportunity.AttachEvaluation(CreateEvaluation(opportunity.Id, DateTimeOffset.UtcNow, 80, EvaluationTrigger.InitialSubmission));
        db.Opportunities.Add(opportunity);
        await db.SaveChangesAsync();

        var saved = await db.Opportunities.Include(x => x.Evaluations).ThenInclude(x => x.Findings).SingleAsync();
        saved.Evaluations.Should().ContainSingle();
        saved.CurrentEvaluation.Should().NotBeNull();
        saved.CurrentEvaluation!.Findings.Should().NotBeEmpty();
    }

    [Fact]
    public async Task Unique_content_hash_is_enforced()
    {
        await using var db = CreateContext();
        await db.Database.MigrateAsync();

        var first = CreateOpportunity();
        var second = new Opportunity(
            Guid.NewGuid(),
            CreateInput("Acme", "Director of Engineering", first.RawPostingText, "Remote", null, first.ContentHash),
            DateTimeOffset.UtcNow);

        db.Opportunities.Add(first);
        db.Opportunities.Add(second);

        var act = () => db.SaveChangesAsync();
        await act.Should().ThrowAsync<DbUpdateException>();
    }

    [Fact]
    public async Task Idempotent_profile_seed_only_creates_one_profile()
    {
        await using var db = CreateContext();
        await db.Database.MigrateAsync();
        var initializer = new DatabaseInitializer(db, NullLogger<DatabaseInitializer>.Instance);

        await initializer.InitializeAsync();
        await initializer.InitializeAsync();

        var count = await db.CareerProfiles.CountAsync();
        count.Should().Be(1);
    }

    [Fact]
    public async Task Transactional_submit_persists_opportunity_and_query_projects_dtos()
    {
        await using var db = CreateContext();
        await db.Database.MigrateAsync();
        db.CareerProfiles.Add(CareerProfileSeed.Create());
        await db.SaveChangesAsync();

        var store = new OpportunityStore(db);
        var profileStore = new CareerProfileStore(db);
        var evaluator = new DeterministicOpportunityEvaluator();
        var submit = new SubmitOpportunityService(store, profileStore, evaluator, new TestSystemClock(new DateTimeOffset(2026, 07, 25, 13, 0, 0, TimeSpan.Zero)));

        var result = await submit.SubmitAsync(
            new SubmitOpportunityRequest(
                "Acme",
                "Director of Engineering",
                "Remote anywhere in Canada. Lead multiple teams across a healthcare technology SaaS platform with analytics and data platform responsibilities. CAD 210000 - 240000 base.",
                "Remote",
                "https://example.com/job"),
            CancellationToken.None);

        result.IsDuplicate.Should().BeFalse();

        var summaries = await store.GetAllSummariesAsync(CancellationToken.None);
        var details = await store.GetDetailsAsync(result.OpportunityId, CancellationToken.None);

        summaries.Should().ContainSingle();
        summaries[0].Score.Should().NotBeNull();
        summaries[0].CompletenessStatus.Should().NotBeNull();
        details.Should().NotBeNull();
        details!.CurrentEvaluation.Should().NotBeNull();
        details.CurrentEvaluation!.Findings.Should().NotBeEmpty();
        details.CurrentEvaluation.ObservedScore.Should().BeGreaterThan(0);
        details.CurrentEvaluation.PotentialScore.Should().BeGreaterThanOrEqualTo(details.CurrentEvaluation.ObservedScore);
        details.EvaluationCount.Should().Be(1);
    }

    [Fact]
    public async Task Query_projects_current_evaluation_and_history_order()
    {
        await using var db = CreateContext();
        await db.Database.MigrateAsync();

        var opportunity = CreateOpportunity();
        var initial = CreateEvaluation(opportunity.Id, new DateTimeOffset(2026, 07, 24, 12, 0, 0, TimeSpan.Zero), 70, EvaluationTrigger.InitialSubmission);
        var edited = CreateEvaluation(opportunity.Id, new DateTimeOffset(2026, 07, 25, 12, 0, 0, TimeSpan.Zero), 85, EvaluationTrigger.OpportunityEdited);
        opportunity.AttachEvaluation(initial);
        opportunity.AttachEvaluation(edited);
        db.Opportunities.Add(opportunity);
        await db.SaveChangesAsync();

        var store = new OpportunityStore(db);
        var details = await store.GetDetailsAsync(opportunity.Id, CancellationToken.None);

        details.Should().NotBeNull();
        details!.CurrentEvaluation.Should().NotBeNull();
        details.CurrentEvaluation!.EvaluationId.Should().Be(edited.Id);
        details.CurrentEvaluation.Trigger.Should().Be(EvaluationTrigger.OpportunityEdited);
        details.CurrentEvaluation.ObservedScore.Should().Be(85);
        details.CurrentEvaluation.PotentialScore.Should().Be(85);
        details.EvaluationCount.Should().Be(2);
        details.EvaluationHistory.Select(x => x.EvaluationId).Should().ContainInOrder(edited.Id, initial.Id);
    }

    [Fact]
    public async Task Duplicate_detection_ignores_same_opportunity_when_finding_other_by_hash()
    {
        await using var db = CreateContext();
        await db.Database.MigrateAsync();

        var first = CreateOpportunity();
        var second = new Opportunity(
            Guid.NewGuid(),
            CreateInput(
                "Contoso",
                "VP Engineering",
                new string('y', 120),
                "Remote",
                null,
                OpportunityContentHasher.ComputeHash("Contoso", "VP Engineering", new string('y', 120))),
            DateTimeOffset.UtcNow);

        db.Opportunities.AddRange(first, second);
        await db.SaveChangesAsync();

        var store = new OpportunityStore(db);

        var same = await store.FindOtherByContentHashAsync(first.Id, first.ContentHash, CancellationToken.None);
        var other = await store.FindOtherByContentHashAsync(first.Id, second.ContentHash, CancellationToken.None);

        same.Should().BeNull();
        other.Should().NotBeNull();
        other!.Id.Should().Be(second.Id);
    }

    [Fact]
    public async Task Existing_initial_create_database_migrates_and_backfills_evaluation_history_columns()
    {
        var opportunityId = Guid.NewGuid();
        var evaluationId = Guid.NewGuid();
        var profileId = Guid.NewGuid();
        const string posting = "Remote anywhere in Canada. Lead multiple engineering teams across SaaS and analytics delivery initiatives with executive stakeholders.";
        var submittedAt = new DateTimeOffset(2026, 07, 20, 12, 0, 0, TimeSpan.Zero);
        var evaluatedAt = new DateTimeOffset(2026, 07, 21, 12, 0, 0, TimeSpan.Zero);

        await using (var db = CreateContext())
        {
            await db.Database.MigrateAsync("20260725175322_InitialCreate");

            await db.Database.ExecuteSqlInterpolatedAsync(
                $@"INSERT INTO Opportunities (Id, CompanyName, Title, RawPostingText, LocationText, SourceUrl, ContentHash, Status, SubmittedAt, UpdatedAt)
                   VALUES ({opportunityId}, {"Acme"}, {"Director of Engineering"}, {posting}, {"Remote"}, {"https://example.com/jobs/legacy"}, {"LEGACYHASH0001"}, {"New"}, {submittedAt}, {null});");

            await db.Database.ExecuteSqlInterpolatedAsync(
                $@"INSERT INTO JobEvaluations (Id, OpportunityId, CareerProfileId, CareerProfileVersion, TotalScore, Recommendation, EvaluatedAt)
                   VALUES ({evaluationId}, {opportunityId}, {profileId}, {1}, {78}, {"Review"}, {evaluatedAt});");
        }

        await using (var db = CreateContext())
        {
            await db.Database.MigrateAsync();

            var evaluation = await db.JobEvaluations.SingleAsync(x => x.Id == evaluationId);
            evaluation.Trigger.Should().Be(EvaluationTrigger.InitialSubmission);
            evaluation.EvaluatorVersion.Should().Be(LegacyEvaluatorVersion);
            evaluation.ObservedScore.Should().Be(78);
            evaluation.PotentialScore.Should().Be(78);
            evaluation.CompletenessStatus.Should().Be(EvaluationCompletenessStatus.Unknown);

            var store = new OpportunityStore(db);
            var details = await store.GetDetailsAsync(opportunityId, CancellationToken.None);
            details.Should().NotBeNull();
            details!.EvaluationCount.Should().Be(1);
            details.CurrentEvaluation.Should().NotBeNull();
            details.CurrentEvaluation!.Trigger.Should().Be(EvaluationTrigger.InitialSubmission);
            details.CurrentEvaluation.EvaluatorVersion.Should().Be(LegacyEvaluatorVersion);
            details.CurrentEvaluation.CompletenessStatus.Should().Be(EvaluationCompletenessStatus.Unknown);
        }
    }

    [Fact]
    public async Task Summary_projection_includes_provisional_status()
    {
        await using var db = CreateContext();
        await db.Database.MigrateAsync();

        var opportunity = CreateOpportunity();
        opportunity.AttachEvaluation(CreateEvaluation(
            opportunity.Id,
            DateTimeOffset.UtcNow,
            82,
            EvaluationTrigger.ManualReevaluation,
            observedScore: 82,
            potentialScore: 92,
            evidenceCompletenessPercent: 68,
            completenessStatus: EvaluationCompletenessStatus.PartiallyComplete,
            isProvisional: true));
        db.Opportunities.Add(opportunity);
        await db.SaveChangesAsync();

        var store = new OpportunityStore(db);
        var summaries = await store.GetAllSummariesAsync(CancellationToken.None);

        summaries.Should().ContainSingle();
        summaries[0].Score.Should().Be(82);
        summaries[0].PotentialScore.Should().Be(92);
        summaries[0].IsProvisional.Should().BeTrue();
        summaries[0].CompletenessStatus.Should().Be(EvaluationCompletenessStatus.PartiallyComplete);
    }

    [Fact]
    public async Task Editing_location_adds_new_evaluation_without_concurrency_failure()
    {
        await using var db = CreateContext();
        await db.Database.MigrateAsync();
        db.CareerProfiles.Add(CareerProfileSeed.Create());

        var posting = "Remote anywhere in Canada. Lead multiple teams across a healthcare technology SaaS platform with analytics and data platform responsibilities. CAD 210000 - 240000 base.";
        var opportunity = new Opportunity(
            Guid.NewGuid(),
            CreateInput(
                "Acme",
                "Director of Engineering",
                posting,
                "Remote",
                "https://example.com/job",
                OpportunityContentHasher.ComputeHash("Acme", "Director of Engineering", posting)),
            DateTimeOffset.UtcNow.AddDays(-1));
        opportunity.AttachEvaluation(CreateEvaluation(opportunity.Id, DateTimeOffset.UtcNow.AddDays(-1), 80, EvaluationTrigger.InitialSubmission));

        db.Opportunities.Add(opportunity);
        await db.SaveChangesAsync();

        var store = new OpportunityStore(db);
        var profileStore = new CareerProfileStore(db);
        var service = new EditOpportunityService(
            store,
            profileStore,
            new DeterministicOpportunityEvaluator(),
            new TestSystemClock(DateTimeOffset.UtcNow));

        var result = await service.EditAsync(
            opportunity.Id,
            new EditOpportunityRequest(
                opportunity.CompanyName,
                opportunity.Title,
                opportunity.RawPostingText,
                "Hybrid Toronto",
                opportunity.SourceUrl),
            CancellationToken.None);

        result.Outcome.Should().Be(EditOpportunityOutcome.Success);
        result.ReevaluationCreated.Should().BeTrue();

        var saved = await db.Opportunities.Include(x => x.Evaluations).ThenInclude(x => x.Findings).SingleAsync(x => x.Id == opportunity.Id);
        saved.LocationText.Should().Be("Hybrid Toronto");
        saved.Evaluations.Should().HaveCount(2);
        saved.CurrentEvaluation.Should().NotBeNull();
        saved.CurrentEvaluation!.Trigger.Should().Be(EvaluationTrigger.OpportunityEdited);
    }

    [Fact]
    public async Task Job_application_persists_metadata_and_projects_timeline_newest_first()
    {
        await using var db = CreateContext();
        await db.Database.MigrateAsync();

        var opportunity = CreateOpportunity();
        opportunity.AttachEvaluation(CreateEvaluation(opportunity.Id, DateTimeOffset.UtcNow, 80, EvaluationTrigger.InitialSubmission));

        var application = JobApplication.Start(
            Guid.NewGuid(),
            opportunity.Id,
            ApplicationStage.Interested,
            new DateTimeOffset(2026, 08, 04, 10, 0, 0, TimeSpan.Zero));
        application.UpdateMetadata(
            new DateTimeOffset(2026, 08, 05, 8, 30, 0, TimeSpan.Zero),
            new DateTimeOffset(2026, 08, 08, 9, 0, 0, TimeSpan.Zero),
            WaitingOn.Employer,
            "Jane Recruiter",
            "jane@example.com",
            "resume-v3",
            "cover-v2",
            "https://example.com/apply",
            "Need to follow up after the screen.");
        application.AddActivity(
            Guid.NewGuid(),
            new DateTimeOffset(2026, 08, 06, 13, 0, 0, TimeSpan.Zero),
            ApplicationActivityType.NoteAdded,
            "Sent thank-you note",
            "Included follow-up questions.");
        application.ChangeStage(
            ApplicationStage.RecruiterScreen,
            new DateTimeOffset(2026, 08, 07, 11, 0, 0, TimeSpan.Zero),
            summary: "Recruiter screen scheduled.");

        db.Opportunities.Add(opportunity);
        db.JobApplications.Add(application);
        await db.SaveChangesAsync();

        var store = new JobApplicationStore(db);
        var details = await store.GetDetailsByOpportunityIdAsync(opportunity.Id, CancellationToken.None);

        details.Should().NotBeNull();
        details!.WaitingOn.Should().Be(WaitingOn.Employer);
        details.CurrentContactName.Should().Be("Jane Recruiter");
        details.CurrentContactEmail.Should().Be("jane@example.com");
        details.ResumeVersion.Should().Be("resume-v3");
        details.CoverLetterVersion.Should().Be("cover-v2");
        details.ApplicationUrl.Should().Be("https://example.com/apply");
        details.Notes.Should().Be("Need to follow up after the screen.");
        details.Activities.Select(x => x.Summary).Should().ContainInOrder("Recruiter screen scheduled.", "Sent thank-you note", "Stage changed to Interested.");
    }

    [Fact]
    public async Task Application_list_orders_overdue_follow_up_before_recent_activity()
    {
        await using var db = CreateContext();
        await db.Database.MigrateAsync();

        var overdueOpportunity = CreateOpportunity();
        overdueOpportunity.AttachEvaluation(CreateEvaluation(overdueOpportunity.Id, DateTimeOffset.UtcNow.AddDays(-2), 88, EvaluationTrigger.InitialSubmission));
        var recentOpportunity = new Opportunity(
            Guid.NewGuid(),
            CreateInput(
                "Contoso",
                "VP Engineering",
                new string('y', 120),
                "Hybrid",
                "https://example.com/contoso",
                OpportunityContentHasher.ComputeHash("Contoso", "VP Engineering", new string('y', 120))),
            DateTimeOffset.UtcNow.AddDays(-4));
        recentOpportunity.AttachEvaluation(CreateEvaluation(recentOpportunity.Id, DateTimeOffset.UtcNow.AddDays(-1), 75, EvaluationTrigger.InitialSubmission));

        var overdueApplication = JobApplication.Start(Guid.NewGuid(), overdueOpportunity.Id, ApplicationStage.Applied, new DateTimeOffset(2026, 08, 01, 9, 0, 0, TimeSpan.Zero), new DateTimeOffset(2026, 08, 01, 9, 0, 0, TimeSpan.Zero));
        overdueApplication.UpdateMetadata(null, new DateTimeOffset(2026, 08, 03, 9, 0, 0, TimeSpan.Zero), WaitingOn.Employer, null, null, null, null, null, null);
        overdueApplication.AddActivity(Guid.NewGuid(), new DateTimeOffset(2026, 08, 02, 9, 0, 0, TimeSpan.Zero), ApplicationActivityType.FollowUpSent, "Initial follow-up");

        var recentApplication = JobApplication.Start(Guid.NewGuid(), recentOpportunity.Id, ApplicationStage.RecruiterScreen, new DateTimeOffset(2026, 08, 03, 9, 0, 0, TimeSpan.Zero));
        recentApplication.UpdateMetadata(null, new DateTimeOffset(2026, 08, 10, 9, 0, 0, TimeSpan.Zero), WaitingOn.Employer, null, null, null, null, null, null);
        recentApplication.AddActivity(Guid.NewGuid(), new DateTimeOffset(2026, 08, 04, 12, 0, 0, TimeSpan.Zero), ApplicationActivityType.EmployerResponseReceived, "Recruiter replied");

        db.Opportunities.AddRange(overdueOpportunity, recentOpportunity);
        db.JobApplications.AddRange(overdueApplication, recentApplication);
        await db.SaveChangesAsync();

        var store = new JobApplicationStore(db);
        var items = await store.ListAsync(
            ApplicationListFilter.Active,
            new DateTimeOffset(2026, 08, 04, 15, 0, 0, TimeSpan.Zero),
            CancellationToken.None);

        items.Select(x => x.CompanyName).Should().ContainInOrder("Acme", "Contoso");
        items[0].IsFollowUpOverdue.Should().BeTrue();
        items[1].IsFollowUpOverdue.Should().BeFalse();
    }

    [Fact]
    public async Task Existing_database_upgrades_to_job_applications_migration()
    {
        var opportunityId = Guid.NewGuid();

        await using (var db = CreateContext())
        {
            await db.Database.MigrateAsync("20260803232213_AddEvaluationCompleteness");

            await db.Database.ExecuteSqlInterpolatedAsync(
                $@"INSERT INTO Opportunities (Id, CompanyName, Title, RawPostingText, LocationText, SourceUrl, ContentHash, Status, SubmittedAt, UpdatedAt)
                   VALUES ({opportunityId}, {"Acme"}, {"Director of Engineering"}, {new string('z', 120)}, {"Remote"}, {"https://example.com/jobs/legacy"}, {"LEGACYHASH0002"}, {"New"}, {DateTimeOffset.UtcNow}, {null});");
        }

        await using (var db = CreateContext())
        {
            await db.Database.MigrateAsync();

            var appliedMigrations = await db.Database.GetAppliedMigrationsAsync();
            appliedMigrations.Should().Contain(x => x.Contains("AddJobApplications", StringComparison.Ordinal));

            var opportunityExists = await db.Opportunities.AnyAsync(x => x.Id == opportunityId);
            opportunityExists.Should().BeTrue();
        }
    }

    private CareerIntelligenceDbContext CreateContext() => new(_options);

    private static Opportunity CreateOpportunity()
    {
        var posting = new string('x', 120);
        return new Opportunity(
            Guid.NewGuid(),
            CreateInput("Acme", "Director of Engineering", posting, "Remote", null, OpportunityContentHasher.ComputeHash("Acme", "Director of Engineering", posting)),
            DateTimeOffset.UtcNow);
    }

    private static OpportunityDetailsInput CreateInput(string companyName, string title, string rawPostingText, string? locationText, string? sourceUrl, string contentHash)
        => new(
            companyName,
            title,
            rawPostingText,
            locationText,
            sourceUrl,
            WorkArrangement.Unknown,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            contentHash);

    private static JobEvaluation CreateEvaluation(
        Guid opportunityId,
        DateTimeOffset evaluatedAt,
        int totalScore,
        EvaluationTrigger trigger,
        int? observedScore = null,
        int? potentialScore = null,
        int evidenceCompletenessPercent = 0,
        EvaluationCompletenessStatus completenessStatus = EvaluationCompletenessStatus.Unknown,
        bool isProvisional = false)
    {
        var evaluationId = Guid.NewGuid();
        return new JobEvaluation(
            evaluationId,
            opportunityId,
            Guid.NewGuid(),
            1,
            totalScore,
            Recommendation.Apply,
            evaluatedAt,
            trigger,
            DeterministicOpportunityEvaluator.CurrentEvaluatorVersion,
            [new EvaluationFinding(Guid.NewGuid(), evaluationId, FindingType.Strength, "Title", "Leadership match", 20, "director")],
            observedScore,
            potentialScore,
            evidenceCompletenessPercent,
            completenessStatus,
            isProvisional);
    }

    private sealed class TestSystemClock(DateTimeOffset utcNow) : ISystemClock
    {
        public DateTimeOffset UtcNow { get; } = utcNow;
    }

    public void Dispose()
    {
        _connection.Dispose();
    }
}
