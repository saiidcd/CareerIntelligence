using CareerIntelligence.Application.Opportunities;
using FluentAssertions;

namespace CareerIntelligence.Application.Tests;

public sealed class JobPageRetrievalOptionsRulesTests
{
    [Fact]
    public void Default_options_are_valid()
    {
        var act = () => JobPageRetrievalOptionsRules.Validate(new JobPageRetrievalOptions());

        act.Should().NotThrow();
    }

    [Fact]
    public void Invalid_timeout_is_rejected()
    {
        var act = () => JobPageRetrievalOptionsRules.Validate(new JobPageRetrievalOptions { TimeoutSeconds = 0 });

        act.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void Invalid_byte_limit_is_rejected()
    {
        var act = () => JobPageRetrievalOptionsRules.Validate(new JobPageRetrievalOptions { MaximumResponseBytes = 0 });

        act.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void Invalid_redirect_limit_is_rejected()
    {
        var act = () => JobPageRetrievalOptionsRules.Validate(new JobPageRetrievalOptions { MaximumRedirects = -1 });

        act.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void Invalid_minimum_text_length_is_rejected()
    {
        var act = () => JobPageRetrievalOptionsRules.Validate(new JobPageRetrievalOptions { MinimumExtractedTextLength = 10 });

        act.Should().Throw<InvalidOperationException>();
    }
}
