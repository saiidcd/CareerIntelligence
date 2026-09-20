using CareerIntelligence.Application.Abstractions;
using CareerIntelligence.Application.JobApplications;
using CareerIntelligence.Application.Opportunities;
using CareerIntelligence.Domain;
using FluentAssertions;

namespace CareerIntelligence.Application.Tests;

public sealed class JobApplicationServiceTests
{
    [Fact]
    public async Task Create_application_from_opportunity_updates_status_and_persists()
    {
        var opportunity = CreateOpportunity();
        var opportunityStore = new FakeOpportunityStore { ExistingById = opportunity };
        var applicationStore = new FakeJobApplicationStore();
        var service = new CreateApplicationService(applicationStore, opportunityStore, new FakeSystemClock(new DateTimeOffset(2026, 08, 04, 12, 0, 0, TimeSpan.Zero)));

        var result = await service.CreateAsync(
            new CreateApplicationRequest(opportunity.Id, ApplicationStage.Interested),
            CancellationToken.None);

        result.Outcome.Should().Be(CreateApplicationOutcome.Success);
        applicationStore.Added.Should().NotBeNull();
        opportunity.Status.Should().Be(OpportunityStatus.Interested);
    }

    [Fact]
    public async Task Stage_change_creates_history_entry()
    {
        var application = JobApplication.Start(Guid.NewGuid(), Guid.NewGuid(), ApplicationStage.Interested, new DateTimeOffset(2026, 08, 04, 9, 0, 0, TimeSpan.Zero));
        var service = new ChangeApplicationStageService(new FakeJobApplicationStore { ExistingById = application }, new FakeOpportunityStore());

        var changed = await service.ChangeAsync(
            application.Id,
            new ChangeApplicationStageRequest(ApplicationStage.RecruiterScreen, new DateTimeOffset(2026, 08, 05, 9, 0, 0, TimeSpan.Zero)),
            CancellationToken.None);

        changed.Should().BeTrue();
        application.Activities.Should().HaveCount(2);
        application.Activities.Last().Type.Should().Be(ApplicationActivityType.StageChanged);
    }

    [Fact]
    public async Task Adding_activity_appends_without_overwriting_existing_history()
    {
        var application = JobApplication.Start(Guid.NewGuid(), Guid.NewGuid(), ApplicationStage.Interested, DateTimeOffset.UtcNow.AddDays(-1));
        var service = new AddApplicationActivityService(new FakeJobApplicationStore { ExistingById = application });

        var added = await service.AddAsync(
            application.Id,
            new AddApplicationActivityRequest(DateTimeOffset.UtcNow, ApplicationActivityType.NoteAdded, "Follow-up note", "Sent a message on LinkedIn."),
            CancellationToken.None);

        added.Should().BeTrue();
        application.Activities.Should().HaveCount(2);
        application.Activities.Last().Summary.Should().Be("Follow-up note");
    }

    [Fact]
    public async Task Updating_notes_and_metadata_does_not_create_stage_activity()
    {
        var application = JobApplication.Start(Guid.NewGuid(), Guid.NewGuid(), ApplicationStage.Interested, DateTimeOffset.UtcNow.AddDays(-1));
        var service = new UpdateApplicationMetadataService(new FakeJobApplicationStore { ExistingById = application });

        var updated = await service.UpdateAsync(
            application.Id,
            new UpdateApplicationMetadataRequest(
                null,
                DateTimeOffset.UtcNow.AddDays(2),
                WaitingOn.Candidate,
                "Jane Recruiter",
                "jane@example.com",
                "resume-v4",
                "cover-v2",
                "https://example.com/apply",
                "Need to tailor the intro paragraph."),
            CancellationToken.None);

        updated.Should().BeTrue();
        application.Activities.Should().ContainSingle();
        application.Notes.Should().Be("Need to tailor the intro paragraph.");
        application.WaitingOn.Should().Be(WaitingOn.Candidate);
    }

    private static Opportunity CreateOpportunity()
        => new(
            Guid.NewGuid(),
            new OpportunityDetailsInput(
                "Acme",
                "Director of Engineering",
                new string('x', 120),
                "Remote",
                "https://example.com/job",
                WorkArrangement.Remote,
                EmploymentType.FullTime,
                "Remote across Canada",
                "CAD 200000 - 220000",
                200000,
                220000,
                "CAD",
                "Lead teams",
                "Leadership experience",
                "Healthtech",
                OpportunityContentHasher.ComputeHash("Acme", "Director of Engineering", new string('x', 120))),
            DateTimeOffset.UtcNow);

    private sealed class FakeJobApplicationStore : IJobApplicationStore
    {
        public JobApplication? ExistingById { get; set; }
        public JobApplication? ExistingByOpportunityId { get; set; }
        public JobApplication? Added { get; private set; }

        public Task AddAsync(JobApplication application, CancellationToken cancellationToken)
        {
            Added = application;
            ExistingById = application;
            ExistingByOpportunityId = application;
            return Task.CompletedTask;
        }

        public Task<JobApplicationDetailsDto?> GetDetailsAsync(Guid id, CancellationToken cancellationToken) => Task.FromResult<JobApplicationDetailsDto?>(null);
        public Task<JobApplicationDetailsDto?> GetDetailsByOpportunityIdAsync(Guid opportunityId, CancellationToken cancellationToken) => Task.FromResult<JobApplicationDetailsDto?>(null);
        public Task<JobApplication?> GetByIdAsync(Guid id, CancellationToken cancellationToken) => Task.FromResult(ExistingById?.Id == id ? ExistingById : null);
        public Task<JobApplication?> GetByOpportunityIdAsync(Guid opportunityId, CancellationToken cancellationToken) => Task.FromResult(ExistingByOpportunityId?.OpportunityId == opportunityId ? ExistingByOpportunityId : null);
        public Task<IReadOnlyList<JobApplicationListItemDto>> ListAsync(ApplicationListFilter filter, DateTimeOffset now, CancellationToken cancellationToken) => Task.FromResult<IReadOnlyList<JobApplicationListItemDto>>([]);
        public Task SaveChangesAsync(CancellationToken cancellationToken) => Task.CompletedTask;
    }

    private sealed class FakeOpportunityStore : IOpportunityStore
    {
        public Opportunity? ExistingById { get; set; }

        public Task AddAsync(Opportunity opportunity, CancellationToken cancellationToken) => Task.CompletedTask;
        public Task<IApplicationTransaction> BeginTransactionAsync(CancellationToken cancellationToken) => Task.FromResult<IApplicationTransaction>(new FakeTransaction());
        public Task<Opportunity?> FindByContentHashAsync(string contentHash, CancellationToken cancellationToken) => Task.FromResult<Opportunity?>(null);
        public Task<Opportunity?> FindOtherByContentHashAsync(Guid opportunityId, string contentHash, CancellationToken cancellationToken) => Task.FromResult<Opportunity?>(null);
        public Task<IReadOnlyList<OpportunitySummaryDto>> GetAllSummariesAsync(CancellationToken cancellationToken) => Task.FromResult<IReadOnlyList<OpportunitySummaryDto>>([]);
        public Task<OpportunityDetailsDto?> GetDetailsAsync(Guid id, CancellationToken cancellationToken) => Task.FromResult<OpportunityDetailsDto?>(null);
        public Task<Opportunity?> GetByIdAsync(Guid id, CancellationToken cancellationToken) => Task.FromResult(ExistingById?.Id == id ? ExistingById : null);
        public Task SaveChangesAsync(CancellationToken cancellationToken) => Task.CompletedTask;
        public void TrackNewEvaluation(JobEvaluation evaluation)
        {
        }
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
