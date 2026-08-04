using CareerIntelligence.Domain;
using FluentAssertions;

namespace CareerIntelligence.Domain.Tests;

public sealed class OpportunityDomainTests
{
    [Fact]
    public void Opportunity_requires_core_fields()
    {
        var act = () => new Opportunity(Guid.NewGuid(), CreateInput("", " ", "short", null, null, "hash"), DateTimeOffset.UtcNow);

        act.Should().Throw<DomainValidationException>();
    }

    [Fact]
    public void Normalization_produces_same_hash_for_equivalent_whitespace()
    {
        var first = OpportunityContentHasher.ComputeHash("Acme", "Director of Engineering", "Line 1\r\nLine 2   with   spacing");
        var second = OpportunityContentHasher.ComputeHash(" acme ", "director of engineering", "Line 1\nLine 2 with spacing");

        first.Should().Be(second);
    }

    [Fact]
    public void Different_content_produces_different_hash()
    {
        var first = OpportunityContentHasher.ComputeHash("Acme", "Director", "Posting one");
        var second = OpportunityContentHasher.ComputeHash("Acme", "Director", "Posting two");

        first.Should().NotBe(second);
    }

    [Fact]
    public void Supported_status_transition_succeeds()
    {
        var opportunity = CreateOpportunity();

        opportunity.ChangeStatus(OpportunityStatus.Interested, DateTimeOffset.UtcNow);

        opportunity.Status.Should().Be(OpportunityStatus.Interested);
    }

    [Fact]
    public void Unsupported_status_transition_throws()
    {
        var opportunity = CreateOpportunity();
        opportunity.ChangeStatus(OpportunityStatus.Archived, DateTimeOffset.UtcNow);

        var act = () => opportunity.ChangeStatus(OpportunityStatus.Interested, DateTimeOffset.UtcNow);

        act.Should().Throw<DomainValidationException>();
    }

    [Fact]
    public void Job_evaluation_score_is_clamped()
    {
        var evaluation = new JobEvaluation(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            1,
            120,
            Recommendation.Apply,
            DateTimeOffset.UtcNow,
            EvaluationTrigger.InitialSubmission,
            DeterministicOpportunityEvaluatorVersion(),
            []);

        evaluation.TotalScore.Should().Be(100);
    }

    [Fact]
    public void Hard_exclusion_forces_skip()
    {
        var evaluationId = Guid.NewGuid();
        var evaluation = new JobEvaluation(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            1,
            85,
            Recommendation.Apply,
            DateTimeOffset.UtcNow,
            EvaluationTrigger.InitialSubmission,
            DeterministicOpportunityEvaluatorVersion(),
            [new EvaluationFinding(Guid.NewGuid(), evaluationId, FindingType.Exclusion, "Location", "US only", -30, "US residents only")]);

        evaluation.Recommendation.Should().Be(Recommendation.Skip);
    }

    [Fact]
    public void Update_details_changes_editable_fields_and_timestamp_without_touching_status()
    {
        var submittedAt = DateTimeOffset.UtcNow.AddDays(-1);
        var opportunity = CreateOpportunity(submittedAt);
        var updatedAt = submittedAt.AddHours(2);

        opportunity.ChangeStatus(OpportunityStatus.Interested, submittedAt.AddHours(1));
        opportunity.UpdateDetails(
            CreateInput(
                " Contoso ",
                " Senior Director of Engineering ",
                new string('y', 120),
                " Hybrid ",
                " https://example.com/job ",
                "ZYXWVUT987654321",
                WorkArrangement.Hybrid,
                "Hybrid in Toronto",
                "CAD 200000 - 240000",
                200000,
                240000,
                "CAD",
                "Lead teams",
                "10+ years",
                "Healthtech experience"),
            updatedAt);

        opportunity.CompanyName.Should().Be("Contoso");
        opportunity.Title.Should().Be("Senior Director of Engineering");
        opportunity.RawPostingText.Should().Be(new string('y', 120));
        opportunity.LocationText.Should().Be("Hybrid");
        opportunity.SourceUrl.Should().Be("https://example.com/job");
        opportunity.WorkArrangement.Should().Be(WorkArrangement.Hybrid);
        opportunity.RemotePolicyText.Should().Be("Hybrid in Toronto");
        opportunity.CompensationText.Should().Be("CAD 200000 - 240000");
        opportunity.MinimumBaseSalary.Should().Be(200000);
        opportunity.MaximumBaseSalary.Should().Be(240000);
        opportunity.CompensationCurrency.Should().Be("CAD");
        opportunity.ResponsibilitiesText.Should().Be("Lead teams");
        opportunity.RequiredQualificationsText.Should().Be("10+ years");
        opportunity.PreferredQualificationsText.Should().Be("Healthtech experience");
        opportunity.ContentHash.Should().Be("ZYXWVUT987654321");
        opportunity.Status.Should().Be(OpportunityStatus.Interested);
        opportunity.UpdatedAt.Should().Be(updatedAt);
    }

    [Fact]
    public void Overlong_remote_policy_and_compensation_text_are_rejected_by_domain()
    {
        var remotePolicy = new string('r', 5000);
        var compensation = new string('c', 5000);

        var act = () => new Opportunity(
            Guid.NewGuid(),
            CreateInput(
                "Acme",
                "Director of Engineering",
                new string('x', 120),
                "Remote",
                null,
                "ABCDEF0123456789",
                WorkArrangement.Remote,
                remotePolicy,
                compensation),
            DateTimeOffset.UtcNow);

        act.Should().Throw<DomainValidationException>()
            .WithMessage("*1200 characters or fewer*");
    }

    [Fact]
    public void Attach_evaluation_preserves_history_and_selects_latest_as_current()
    {
        var opportunity = CreateOpportunity();
        var older = CreateEvaluation(opportunity.Id, DateTimeOffset.UtcNow.AddHours(-2), 65, EvaluationTrigger.InitialSubmission);
        var newer = CreateEvaluation(opportunity.Id, DateTimeOffset.UtcNow.AddHours(-1), 82, EvaluationTrigger.OpportunityEdited);

        opportunity.AttachEvaluation(older);
        opportunity.AttachEvaluation(newer);

        opportunity.Evaluations.Should().HaveCount(2);
        opportunity.CurrentEvaluation.Should().Be(newer);
    }

    [Fact]
    public void Attach_evaluation_rejects_other_opportunity()
    {
        var opportunity = CreateOpportunity();
        var evaluation = CreateEvaluation(Guid.NewGuid(), DateTimeOffset.UtcNow, 75, EvaluationTrigger.InitialSubmission);

        var act = () => opportunity.AttachEvaluation(evaluation);

        act.Should().Throw<DomainValidationException>()
            .WithMessage("*belong to the opportunity*");
    }

    [Fact]
    public void Job_evaluation_requires_evaluator_version()
    {
        var act = () => new JobEvaluation(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            1,
            80,
            Recommendation.Apply,
            DateTimeOffset.UtcNow,
            EvaluationTrigger.InitialSubmission,
            "",
            []);

        act.Should().Throw<DomainValidationException>();
    }

    [Fact]
    public void Job_evaluation_requires_valid_trigger()
    {
        var act = () => new JobEvaluation(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            1,
            80,
            Recommendation.Apply,
            DateTimeOffset.UtcNow,
            (EvaluationTrigger)999,
            DeterministicOpportunityEvaluatorVersion(),
            []);

        act.Should().Throw<DomainValidationException>();
    }

    private static Opportunity CreateOpportunity(DateTimeOffset? submittedAt = null)
        => new(Guid.NewGuid(), CreateInput("Acme", "Director of Engineering", new string('x', 120), "Remote", null, "ABCDEF0123456789"), submittedAt ?? DateTimeOffset.UtcNow);

    private static OpportunityDetailsInput CreateInput(
        string companyName,
        string title,
        string rawPostingText,
        string? locationText,
        string? sourceUrl,
        string contentHash,
        WorkArrangement workArrangement = WorkArrangement.Unknown,
        string? remotePolicyText = null,
        string? compensationText = null,
        decimal? minimumBaseSalary = null,
        decimal? maximumBaseSalary = null,
        string? compensationCurrency = null,
        string? responsibilitiesText = null,
        string? requiredQualificationsText = null,
        string? preferredQualificationsText = null)
        => new(
            companyName,
            title,
            rawPostingText,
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
            contentHash);

    private static JobEvaluation CreateEvaluation(Guid opportunityId, DateTimeOffset evaluatedAt, int totalScore, EvaluationTrigger trigger)
    {
        var evaluationId = Guid.NewGuid();
        return new JobEvaluation(
            evaluationId,
            opportunityId,
            Guid.NewGuid(),
            1,
            totalScore,
            Recommendation.Review,
            evaluatedAt,
            trigger,
            DeterministicOpportunityEvaluatorVersion(),
            [new EvaluationFinding(Guid.NewGuid(), evaluationId, FindingType.Strength, "Category", "Reason", 5, "Evidence")]);
    }

    private static string DeterministicOpportunityEvaluatorVersion() => "deterministic-v1";
}
