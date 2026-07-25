using CareerIntelligence.Domain;
using FluentAssertions;

namespace CareerIntelligence.Domain.Tests;

public sealed class OpportunityDomainTests
{
    [Fact]
    public void Opportunity_requires_core_fields()
    {
        var act = () => new Opportunity(Guid.NewGuid(), "", " ", "short", null, null, "hash", DateTimeOffset.UtcNow);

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
            [new EvaluationFinding(Guid.NewGuid(), evaluationId, FindingType.Exclusion, "Location", "US only", -30, "US residents only")]);

        evaluation.Recommendation.Should().Be(Recommendation.Skip);
    }

    private static Opportunity CreateOpportunity()
        => new(Guid.NewGuid(), "Acme", "Director of Engineering", new string('x', 120), "Remote", null, "ABCDEF0123456789", DateTimeOffset.UtcNow);
}
