using CareerIntelligence.Domain;
using FluentAssertions;

namespace CareerIntelligence.Domain.Tests;

public sealed class JobApplicationDomainTests
{
    [Fact]
    public void Create_application_sets_initial_stage_and_history()
    {
        var createdAt = new DateTimeOffset(2026, 08, 04, 10, 0, 0, TimeSpan.Zero);

        var application = JobApplication.Start(Guid.NewGuid(), Guid.NewGuid(), ApplicationStage.Interested, createdAt);

        application.CurrentStage.Should().Be(ApplicationStage.Interested);
        application.LastActivityAt.Should().Be(createdAt);
        application.Activities.Should().ContainSingle();
        application.Activities.Single().Type.Should().Be(ApplicationActivityType.StageChanged);
    }

    [Fact]
    public void Applied_stage_requires_applied_at()
    {
        var act = () => JobApplication.Start(Guid.NewGuid(), Guid.NewGuid(), ApplicationStage.Applied, DateTimeOffset.UtcNow);

        act.Should().Throw<DomainValidationException>()
            .WithMessage("*AppliedAt is required*");
    }

    [Fact]
    public void Stage_change_adds_stage_changed_activity_and_updates_last_activity()
    {
        var createdAt = new DateTimeOffset(2026, 08, 04, 10, 0, 0, TimeSpan.Zero);
        var changedAt = createdAt.AddDays(2);
        var application = JobApplication.Start(Guid.NewGuid(), Guid.NewGuid(), ApplicationStage.Interested, createdAt);

        application.ChangeStage(ApplicationStage.RecruiterScreen, changedAt, summary: "Recruiter screen scheduled.");

        application.CurrentStage.Should().Be(ApplicationStage.RecruiterScreen);
        application.LastActivityAt.Should().Be(changedAt);
        application.Activities.Should().HaveCount(2);
        application.Activities.Last().Summary.Should().Be("Recruiter screen scheduled.");
        application.Activities.Last().PreviousStage.Should().Be(ApplicationStage.Interested);
        application.Activities.Last().NewStage.Should().Be(ApplicationStage.RecruiterScreen);
    }

    [Fact]
    public void Terminal_stage_requires_explicit_reopen()
    {
        var createdAt = new DateTimeOffset(2026, 08, 04, 10, 0, 0, TimeSpan.Zero);
        var application = JobApplication.Start(Guid.NewGuid(), Guid.NewGuid(), ApplicationStage.Accepted, createdAt);

        var act = () => application.ChangeStage(ApplicationStage.InterviewLoop, createdAt.AddDays(1));

        act.Should().Throw<DomainValidationException>()
            .WithMessage("*explicitly reopened*");
    }

    [Fact]
    public void Metadata_updates_do_not_append_activity()
    {
        var application = JobApplication.Start(Guid.NewGuid(), Guid.NewGuid(), ApplicationStage.Interested, DateTimeOffset.UtcNow);

        application.UpdateMetadata(
            null,
            DateTimeOffset.UtcNow.AddDays(2),
            WaitingOn.Employer,
            "Jane Recruiter",
            "jane@example.com",
            "resume-v3",
            "cover-v2",
            "https://example.com/apply",
            "Need to follow up next week.");

        application.Activities.Should().ContainSingle();
        application.WaitingOn.Should().Be(WaitingOn.Employer);
        application.CurrentContactName.Should().Be("Jane Recruiter");
        application.CurrentContactEmail.Should().Be("jane@example.com");
        application.ResumeVersion.Should().Be("resume-v3");
        application.CoverLetterVersion.Should().Be("cover-v2");
        application.ApplicationUrl.Should().Be("https://example.com/apply");
        application.Notes.Should().Be("Need to follow up next week.");
    }

    [Fact]
    public void Manual_stage_changed_activity_is_rejected()
    {
        var application = JobApplication.Start(Guid.NewGuid(), Guid.NewGuid(), ApplicationStage.Interested, DateTimeOffset.UtcNow);

        var act = () => application.AddActivity(Guid.NewGuid(), DateTimeOffset.UtcNow, ApplicationActivityType.StageChanged, "Nope");

        act.Should().Throw<DomainValidationException>()
            .WithMessage("*created automatically*");
    }
}
