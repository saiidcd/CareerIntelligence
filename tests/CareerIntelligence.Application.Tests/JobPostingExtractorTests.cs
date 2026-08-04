using CareerIntelligence.Application.Opportunities;
using CareerIntelligence.Domain;
using FluentAssertions;

namespace CareerIntelligence.Application.Tests;

public sealed class JobPostingExtractorTests
{
    private readonly DeterministicJobPostingExtractor _extractor = new();

    [Fact]
    public void Explicit_labelled_company_and_title_are_extracted()
    {
        var result = _extractor.Extract(
            """
            Company: Serve Robotics
            Job Title: Director of Engineering
            Location: Toronto, ON

            What You'll Do
            - Lead multiple teams
            """);

        result.CompanyName.Value.Should().Be("Serve Robotics");
        result.CompanyName.Confidence.Should().Be(ExtractionConfidence.High);
        result.Title.Value.Should().Be("Director of Engineering");
        result.Title.Confidence.Should().Be(ExtractionConfidence.High);
    }

    [Fact]
    public void Company_can_be_inferred_from_at_company_phrase()
    {
        var result = _extractor.Extract(
            """
            Director of Engineering
            Remote within Canada

            At Example Dynamics, we build workflow software for enterprise teams.

            Responsibilities
            Lead multiple teams across the platform.
            """);

        result.CompanyName.Value.Should().Be("Example Dynamics");
        result.CompanyName.Confidence.Should().Be(ExtractionConfidence.Medium);
    }

    [Fact]
    public void Ambiguous_company_returns_low_or_none()
    {
        var result = _extractor.Extract(
            """
            Apply now
            Engineering leadership opening
            Remote

            Responsibilities
            Lead delivery predictability and execution.
            """);

        result.CompanyName.Confidence.Should().BeOneOf(ExtractionConfidence.Low, ExtractionConfidence.None);
    }

    [Fact]
    public void Title_near_top_is_recognized()
    {
        var result = _extractor.Extract(
            """
            Senior Engineering Manager
            Remote anywhere in Canada

            Responsibilities
            Lead multiple teams.
            """);

        result.Title.Value.Should().Be("Senior Engineering Manager");
        result.Title.Confidence.Should().Be(ExtractionConfidence.Medium);
    }

    [Fact]
    public void About_the_role_is_not_treated_as_title()
    {
        var result = _extractor.Extract(
            """
            About the Role
            Remote in Canada

            Responsibilities
            Lead the data platform.
            """);

        result.Title.Confidence.Should().Be(ExtractionConfidence.None);
    }

    [Fact]
    public void Responsibilities_section_is_extracted()
    {
        var result = _extractor.Extract(
            """
            Director of Engineering

            Responsibilities
            - Lead managers
            - Own technical strategy

            Requirements
            - 10+ years of experience
            """);

        result.Responsibilities.Value.Should().Contain("Lead managers");
        result.Responsibilities.Value.Should().Contain("Own technical strategy");
    }

    [Fact]
    public void Required_qualifications_section_is_extracted()
    {
        var result = _extractor.Extract(
            """
            Head of Engineering

            Requirements
            - Experience leading multiple teams
            - SaaS background

            Preferred Qualifications
            - Healthtech experience
            """);

        result.RequiredQualifications.Value.Should().Contain("leading multiple teams");
    }

    [Fact]
    public void Preferred_qualifications_section_is_extracted()
    {
        var result = _extractor.Extract(
            """
            Head of Engineering

            Minimum Qualifications
            - Experience leading teams

            Nice to Have
            - BI platform background
            """);

        result.PreferredQualifications.Value.Should().Contain("BI platform");
    }

    [Fact]
    public void Apostrophe_variants_are_handled()
    {
        var result = _extractor.Extract(
            """
            Director of Engineering

            What You’ll Do
            Lead multiple teams and improve delivery predictability.
            """);

        result.Responsibilities.Value.Should().Contain("Lead multiple teams");
    }

    [Fact]
    public void Remote_arrangement_is_detected()
    {
        var result = _extractor.Extract(
            """
            Director of Engineering
            This is a fully remote role. Remote within Canada.
            """);

        result.WorkArrangement.Value.Should().Be(WorkArrangement.Remote);
    }

    [Fact]
    public void Hybrid_arrangement_is_detected()
    {
        var result = _extractor.Extract(
            """
            Director of Engineering
            Hybrid role with two days per week in office in Toronto.
            """);

        result.WorkArrangement.Value.Should().Be(WorkArrangement.Hybrid);
    }

    [Fact]
    public void Onsite_arrangement_is_detected()
    {
        var result = _extractor.Extract(
            """
            Director of Engineering
            This is an on-site leadership role and must work from the office.
            """);

        result.WorkArrangement.Value.Should().Be(WorkArrangement.OnSite);
    }

    [Fact]
    public void Remote_collaboration_language_is_not_misclassified_as_remote_work()
    {
        var result = _extractor.Extract(
            """
            Director of Engineering
            You will manage remote collaboration practices across global teams.
            """);

        result.WorkArrangement.Confidence.Should().Be(ExtractionConfidence.None);
    }

    [Fact]
    public void Explicit_canadian_location_is_detected()
    {
        var result = _extractor.Extract(
            """
            Director of Engineering
            Location: Toronto, ON
            """);

        result.Location.Value.Should().Be("Toronto, ON");
        result.Location.Confidence.Should().Be(ExtractionConfidence.High);
    }

    [Fact]
    public void Missing_location_returns_none()
    {
        var result = _extractor.Extract(
            """
            Director of Engineering

            Responsibilities
            Lead multiple teams.
            """);

        result.Location.Confidence.Should().Be(ExtractionConfidence.None);
    }

    [Fact]
    public void Explicit_cad_salary_range_is_extracted()
    {
        var result = _extractor.Extract(
            """
            Compensation
            Base salary: CAD 180,000 to 220,000 plus bonus.
            """);

        result.Compensation.CurrencyValue.Should().Be("CAD");
        result.Compensation.MinimumBaseSalaryValue.Should().Be(180000);
        result.Compensation.MaximumBaseSalaryValue.Should().Be(220000);
    }

    [Fact]
    public void Explicit_usd_salary_range_is_extracted()
    {
        var result = _extractor.Extract(
            """
            Compensation
            Annual salary USD 190,000 - 230,000.
            """);

        result.Compensation.CurrencyValue.Should().Be("USD");
    }

    [Fact]
    public void Ambiguous_dollar_range_leaves_currency_unknown()
    {
        var result = _extractor.Extract(
            """
            Compensation
            Base salary: $180,000 - $220,000.
            """);

        result.Compensation.CurrencyValue.Should().BeNull();
        result.Compensation.MinimumBaseSalaryValue.Should().Be(180000);
        result.Compensation.MaximumBaseSalaryValue.Should().Be(220000);
    }

    [Fact]
    public void K_salary_notation_is_normalized()
    {
        var result = _extractor.Extract(
            """
            Compensation
            180k-220k CAD base salary.
            """);

        result.Compensation.MinimumBaseSalaryValue.Should().Be(180000);
        result.Compensation.MaximumBaseSalaryValue.Should().Be(220000);
    }

    [Fact]
    public void Hourly_rate_is_not_treated_as_annual_base_salary()
    {
        var result = _extractor.Extract(
            """
            Compensation
            Pay range: $80/hour.
            """);

        result.Compensation.MinimumBaseSalaryValue.Should().BeNull();
    }

    [Fact]
    public void Bonus_percentage_is_not_treated_as_salary()
    {
        var result = _extractor.Extract(
            """
            Compensation
            Eligible for a 20% annual bonus.
            """);

        result.Compensation.MinimumBaseSalaryValue.Should().BeNull();
    }

    [Fact]
    public void Experience_years_are_not_treated_as_salary()
    {
        var result = _extractor.Extract(
            """
            Requirements
            10+ years of experience leading software teams.
            """);

        result.Compensation.MinimumBaseSalaryValue.Should().BeNull();
    }

    [Fact]
    public void Employment_type_is_extracted_separately_from_work_arrangement()
    {
        var result = _extractor.Extract(
            """
            Senior Engineering Manager
            Remote
            Full-time
            """);

        result.WorkArrangement.Value.Should().Be(WorkArrangement.Remote);
        result.EmploymentType.Value.Should().Be(EmploymentType.FullTime);
    }

    [Fact]
    public void Ontario_bc_salary_sentence_preserves_range_and_infers_cad_conservatively()
    {
        var result = _extractor.Extract(
            """
            Expected salary ranges
            For candidates living in Ontario and British Columbia, the expected salary range for the role is currently $231,200.00 - $299,200.00.
            """);

        result.Compensation.MinimumBaseSalaryValue.Should().Be(231200);
        result.Compensation.MaximumBaseSalaryValue.Should().Be(299200);
        result.Compensation.CurrencyValue.Should().Be("CAD");
        result.Compensation.Currency.Confidence.Should().Be(ExtractionConfidence.Medium);
    }

    [Fact]
    public void Thumbtack_style_required_heading_stops_before_salary_section()
    {
        var result = _extractor.Extract(
            """
            In order to be successful, you must bring
            - 2+ years of engineering management experience
            - 5+ years building software at scale

            Expected salary ranges
            For candidates living in Ontario and British Columbia, the expected salary range for the role is currently $231,200.00 - $299,200.00.
            """);

        result.RequiredQualifications.Value.Should().Contain("engineering management");
        result.RequiredQualifications.Value.Should().NotContain("Expected salary ranges");
        result.RequiredQualifications.Value.Should().NotContain("$231,200.00");
    }

    [Fact]
    public void Applicant_telemetry_is_not_treated_as_salary_or_remote_policy()
    {
        var result = _extractor.Extract(
            """
            4 days ago
            38 applicants
            Set alert
            """);

        result.Compensation.MinimumBaseSalaryValue.Should().BeNull();
        result.RemotePolicyText.Value.Should().BeNull();
    }

    [Fact]
    public void Conflicting_work_arrangement_lowers_confidence()
    {
        var result = _extractor.Extract(
            """
            Director of Engineering
            This role is fully remote within Canada, but also hybrid with in-office days in Toronto.
            """);

        result.WorkArrangement.Value.Should().Be(WorkArrangement.Unknown);
        result.WorkArrangement.Confidence.Should().Be(ExtractionConfidence.Low);
    }

    [Fact]
    public void Evidence_is_bounded()
    {
        var result = _extractor.Extract(
            """
            Company: Example Corporation With A Very Long Name
            Job Title: Director of Engineering
            Remote anywhere in Canada with collaboration across time zones and detailed policy text that should still be bounded in evidence output.
            """);

        result.CompanyName.Evidence!.Length.Should().BeLessThanOrEqualTo(180);
    }

    [Fact]
    public void Original_input_is_not_modified()
    {
        var posting =
            """
            Director of Engineering

            What You'll Do
            Lead teams.
            """;

        _ = _extractor.Extract(posting);

        posting.Should().Contain("What You'll Do");
    }
}
