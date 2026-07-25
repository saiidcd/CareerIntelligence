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
        opportunity.AttachEvaluation(CreateEvaluation(opportunity.Id), DateTimeOffset.UtcNow);
        db.Opportunities.Add(opportunity);
        await db.SaveChangesAsync();

        var saved = await db.Opportunities.Include(x => x.JobEvaluation).ThenInclude(x => x!.Findings).SingleAsync();
        saved.JobEvaluation.Should().NotBeNull();
        saved.JobEvaluation!.Findings.Should().NotBeEmpty();
    }

    [Fact]
    public async Task Unique_content_hash_is_enforced()
    {
        await using var db = CreateContext();
        await db.Database.MigrateAsync();

        var first = CreateOpportunity();
        var second = new Opportunity(Guid.NewGuid(), "Acme", "Director of Engineering", first.RawPostingText, "Remote", null, first.ContentHash, DateTimeOffset.UtcNow);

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
        var submit = new SubmitOpportunityService(store, profileStore, evaluator);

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
        details.Should().NotBeNull();
        details!.Findings.Should().NotBeEmpty();
    }

    private CareerIntelligenceDbContext CreateContext() => new(_options);

    private static Opportunity CreateOpportunity()
    {
        var posting = new string('x', 120);
        return new Opportunity(Guid.NewGuid(), "Acme", "Director of Engineering", posting, "Remote", null, OpportunityContentHasher.ComputeHash("Acme", "Director of Engineering", posting), DateTimeOffset.UtcNow);
    }

    private static JobEvaluation CreateEvaluation(Guid opportunityId)
    {
        var evaluationId = Guid.NewGuid();
        return new JobEvaluation(
            Guid.NewGuid(),
            opportunityId,
            Guid.NewGuid(),
            1,
            80,
            Recommendation.Apply,
            DateTimeOffset.UtcNow,
            [new EvaluationFinding(Guid.NewGuid(), evaluationId, FindingType.Strength, "Title", "Leadership match", 20, "director")]);
    }

    public void Dispose()
    {
        _connection.Dispose();
    }
}
