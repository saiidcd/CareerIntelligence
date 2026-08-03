using System.Runtime.CompilerServices;
using CareerIntelligence.Application.Abstractions;
using CareerIntelligence.Application.Opportunities;
using CareerIntelligence.Domain;
using FluentAssertions;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging.Abstractions;

namespace CareerIntelligence.Application.Tests;

public sealed class AiExtractionWorkflowTests
{
    [Fact]
    public async Task Composite_provider_returns_deterministic_result_when_ai_disabled()
    {
        var deterministic = CreateResult(
            companyName: Field("Acme", ExtractionConfidence.High, ExtractionSource.Deterministic, "Company: Acme"),
            location: Field<string>(null, ExtractionConfidence.None, ExtractionSource.None, null));
        var provider = CreateCompositeProvider(
            deterministic,
            new AiExtractionOptions { Enabled = false },
            aiProvider: new FakeAiProvider(_ => throw new InvalidOperationException("AI should not be called.")));

        var outcome = await provider.ExtractAsync(new JobPostingExtractionRequest("Company: Acme"), CancellationToken.None);

        outcome.Result.Should().BeEquivalentTo(deterministic);
        outcome.AiFallbackAttempted.Should().BeFalse();
    }

    [Fact]
    public async Task Composite_provider_skips_ai_when_no_weak_fields_exist()
    {
        var deterministic = CreateResult(
            companyName: Field("Acme", ExtractionConfidence.High, ExtractionSource.Deterministic, "Company: Acme"),
            title: Field("Director of Engineering", ExtractionConfidence.High, ExtractionSource.Deterministic, "Director of Engineering"),
            location: Field("Toronto, ON", ExtractionConfidence.High, ExtractionSource.Deterministic, "Toronto, ON"),
            workArrangement: new ExtractedField<WorkArrangement>(WorkArrangement.Hybrid, ExtractionConfidence.High, ExtractionSource.Deterministic, "Hybrid role"),
            employmentType: new ExtractedField<EmploymentType>(EmploymentType.FullTime, ExtractionConfidence.High, ExtractionSource.Deterministic, "Full-time"),
            remotePolicy: Field("Two days in office.", ExtractionConfidence.High, ExtractionSource.Deterministic, "Two days in office."),
            compensation: new ExtractedCompensation("CAD 180000 to 220000", 180000, 220000, "CAD", ExtractionConfidence.High, ExtractionSource.Deterministic, "CAD 180000 to 220000"),
            responsibilities: Field("Lead multiple teams.", ExtractionConfidence.High, ExtractionSource.Deterministic, "Lead multiple teams."),
            requiredQualifications: Field("10+ years of experience.", ExtractionConfidence.High, ExtractionSource.Deterministic, "10+ years of experience."),
            preferredQualifications: Field("Healthtech background.", ExtractionConfidence.High, ExtractionSource.Deterministic, "Healthtech background."));
        var aiProvider = new FakeAiProvider(_ => throw new InvalidOperationException("AI should not be called."));
        var provider = CreateCompositeProvider(deterministic, new AiExtractionOptions { Enabled = true }, aiProvider);

        var outcome = await provider.ExtractAsync(new JobPostingExtractionRequest("Company: Acme"), CancellationToken.None);

        outcome.AiFallbackAttempted.Should().BeFalse();
        aiProvider.CallCount.Should().Be(0);
    }

    [Fact]
    public async Task Composite_provider_only_requests_weak_fields_and_preserves_high_confidence_values()
    {
        var deterministic = CreateResult(
            companyName: Field<string>(null, ExtractionConfidence.None, ExtractionSource.None, null),
            title: Field("Director of Engineering", ExtractionConfidence.High, ExtractionSource.Deterministic, "Director of Engineering"),
            location: Field<string>(null, ExtractionConfidence.Low, ExtractionSource.None, null));
        IReadOnlySet<JobPostingField>? requestedFields = null;
        var aiProvider = new FakeAiProvider(request =>
        {
            requestedFields = request.RequestedFields;
            return AiJobPostingExtractionAttemptResult.Success(
                CreateResult(
                    companyName: Field("Serve Robotics", ExtractionConfidence.Medium, ExtractionSource.ArtificialIntelligence, "Serve Robotics"),
                    title: Field("Changed Title", ExtractionConfidence.High, ExtractionSource.ArtificialIntelligence, "Changed Title"),
                    location: Field("Toronto, ON", ExtractionConfidence.Medium, ExtractionSource.ArtificialIntelligence, "Toronto, ON")));
        });
        var provider = CreateCompositeProvider(deterministic, new AiExtractionOptions { Enabled = true }, aiProvider);

        var outcome = await provider.ExtractAsync(new JobPostingExtractionRequest("Serve Robotics Director of Engineering Toronto, ON"), CancellationToken.None);

        requestedFields.Should().Contain(JobPostingField.CompanyName);
        requestedFields.Should().Contain(JobPostingField.Location);
        requestedFields.Should().NotContain(JobPostingField.Title);
        outcome.AiFallbackAttempted.Should().BeTrue();
        outcome.AiFallbackSucceeded.Should().BeTrue();
        outcome.Result.CompanyName.Value.Should().Be("Serve Robotics");
        outcome.Result.CompanyName.Source.Should().Be(ExtractionSource.ArtificialIntelligence);
        outcome.Result.Location.Value.Should().Be("Toronto, ON");
        outcome.Result.Title.Value.Should().Be("Director of Engineering");
        outcome.Result.Title.Source.Should().Be(ExtractionSource.Deterministic);
        aiProvider.CallCount.Should().Be(1);
    }

    [Fact]
    public async Task Composite_provider_merges_compensation_as_a_unit()
    {
        var deterministic = CreateResult(
            compensation: new ExtractedCompensation(null, null, null, null, ExtractionConfidence.None, ExtractionSource.None, null));
        var aiProvider = new FakeAiProvider(_ => AiJobPostingExtractionAttemptResult.Success(
            CreateResult(
                compensation: new ExtractedCompensation(
                    "CAD 180000 to 220000 base",
                    180000,
                    220000,
                    "CAD",
                    ExtractionConfidence.Medium,
                    ExtractionSource.ArtificialIntelligence,
                    "CAD 180000 to 220000"))));
        var provider = CreateCompositeProvider(deterministic, new AiExtractionOptions { Enabled = true }, aiProvider);

        var outcome = await provider.ExtractAsync(new JobPostingExtractionRequest("CAD 180000 to 220000 base"), CancellationToken.None);

        outcome.Result.Compensation.MinimumBaseSalaryValue.Should().Be(180000);
        outcome.Result.Compensation.MaximumBaseSalaryValue.Should().Be(220000);
        outcome.Result.Compensation.CurrencyValue.Should().Be("CAD");
        outcome.Result.Compensation.Source.Should().Be(ExtractionSource.ArtificialIntelligence);
    }

    [Fact]
    public async Task Composite_provider_returns_warning_when_ai_fails()
    {
        var deterministic = CreateResult(companyName: Field<string>(null, ExtractionConfidence.None, ExtractionSource.None, null));
        var aiProvider = new FakeAiProvider(_ => AiJobPostingExtractionAttemptResult.Failure(
            new JobPostingExtractionWarning(
                JobPostingExtractionWarningCode.AiUnavailable,
                "AI-assisted extraction was unavailable. Deterministic results are shown.")));
        var provider = CreateCompositeProvider(deterministic, new AiExtractionOptions { Enabled = true }, aiProvider);

        var outcome = await provider.ExtractAsync(new JobPostingExtractionRequest("No company listed"), CancellationToken.None);

        outcome.AiFallbackAttempted.Should().BeTrue();
        outcome.AiFallbackSucceeded.Should().BeFalse();
        outcome.Warnings.Should().ContainSingle();
        outcome.Warnings[0].Code.Should().Be(JobPostingExtractionWarningCode.AiUnavailable);
        outcome.Result.Should().BeEquivalentTo(deterministic);
    }

    [Fact]
    public async Task Llm_provider_accepts_valid_structured_json()
    {
        const string posting = "Company: Serve Robotics\nLocation: Toronto, ON";
        var chatClient = new FakeChatClient(
            """
            {
              "companyName": { "value": "Serve Robotics", "confidence": "Medium", "evidence": "Serve Robotics" },
              "location": { "value": "Toronto, ON", "confidence": "Medium", "evidence": "Toronto, ON" }
            }
            """);
        var provider = CreateLlmProvider(chatClient);

        var attempt = await provider.ExtractWeakFieldsAsync(
            new JobPostingExtractionRequest(posting, new HashSet<JobPostingField> { JobPostingField.CompanyName, JobPostingField.Location }),
            CancellationToken.None);

        attempt.Succeeded.Should().BeTrue();
        attempt.Result.CompanyName.Value.Should().Be("Serve Robotics");
        attempt.Result.CompanyName.Source.Should().Be(ExtractionSource.ArtificialIntelligence);
        attempt.Result.Location.Value.Should().Be("Toronto, ON");
    }

    [Fact]
    public async Task Llm_provider_rejects_unrequested_fields()
    {
        const string posting = "Company: Serve Robotics\nLocation: Toronto, ON";
        var chatClient = new FakeChatClient(
            """
            {
              "companyName": { "value": "Serve Robotics", "confidence": "Medium", "evidence": "Serve Robotics" }
            }
            """);
        var provider = CreateLlmProvider(chatClient);

        var attempt = await provider.ExtractWeakFieldsAsync(
            new JobPostingExtractionRequest(posting, new HashSet<JobPostingField> { JobPostingField.Location }),
            CancellationToken.None);

        attempt.Succeeded.Should().BeFalse();
        attempt.Warning!.Code.Should().Be(JobPostingExtractionWarningCode.AiUnavailable);
    }

    [Fact]
    public async Task Llm_provider_rejects_evidence_missing_from_posting()
    {
        const string posting = "Company: Serve Robotics";
        var chatClient = new FakeChatClient(
            """
            {
              "companyName": { "value": "Serve Robotics", "confidence": "Medium", "evidence": "Example Dynamics" }
            }
            """);
        var provider = CreateLlmProvider(chatClient);

        var attempt = await provider.ExtractWeakFieldsAsync(
            new JobPostingExtractionRequest(posting, new HashSet<JobPostingField> { JobPostingField.CompanyName }),
            CancellationToken.None);

        attempt.Succeeded.Should().BeFalse();
        attempt.Warning!.Code.Should().Be(JobPostingExtractionWarningCode.AiUnavailable);
    }

    [Fact]
    public async Task Llm_provider_rejects_invalid_salary_range()
    {
        const string posting = "Compensation: CAD 220000 to 180000";
        var chatClient = new FakeChatClient(
            """
            {
              "compensation": {
                "compensationText": "CAD 220000 to 180000",
                "minimumBaseSalary": 220000,
                "maximumBaseSalary": 180000,
                "currency": "CAD",
                "confidence": "Medium",
                "evidence": "CAD 220000 to 180000"
              }
            }
            """);
        var provider = CreateLlmProvider(chatClient);

        var attempt = await provider.ExtractWeakFieldsAsync(
            new JobPostingExtractionRequest(posting, new HashSet<JobPostingField> { JobPostingField.Compensation }),
            CancellationToken.None);

        attempt.Succeeded.Should().BeFalse();
    }

    [Fact]
    public async Task Llm_provider_prompt_includes_factual_constraints_and_requested_fields()
    {
        const string posting = "Company: Serve Robotics\nRemote within Canada";
        var chatClient = new FakeChatClient(
            """
            {
              "companyName": { "value": null, "confidence": "None", "evidence": null }
            }
            """);
        var provider = CreateLlmProvider(chatClient);

        await provider.ExtractWeakFieldsAsync(
            new JobPostingExtractionRequest(posting, new HashSet<JobPostingField> { JobPostingField.CompanyName }),
            CancellationToken.None);

        chatClient.Messages.Should().HaveCount(3);
        chatClient.Messages[0].Text.Should().Contain("Extract only facts present in the posting.");
        chatClient.Messages[0].Text.Should().Contain("Do not use outside knowledge.");
        chatClient.Messages[1].Text.Should().Contain("only these requested fields: companyName");
    }

    [Fact]
    public async Task Submit_service_does_not_call_ai_provider()
    {
        var store = new FakeOpportunityStore();
        var profileStore = new FakeCareerProfileStore(CreateProfile());
        var submitService = new SubmitOpportunityService(
            store,
            profileStore,
            new DeterministicOpportunityEvaluator(),
            new FakeSystemClock(DateTimeOffset.UtcNow));

        var result = await submitService.SubmitAsync(
            new SubmitOpportunityRequest(
                "Acme",
                "Director of Engineering",
                "Remote anywhere in Canada. Lead multiple teams across a healthcare technology SaaS platform with analytics responsibilities and a compensation range of CAD 180000 to 220000.",
                "Remote",
                null),
            CancellationToken.None);

        result.IsDuplicate.Should().BeFalse();
        store.AddedOpportunities.Should().HaveCount(1);
    }

    private static CompositeJobPostingExtractionProvider CreateCompositeProvider(
        JobPostingExtractionResult deterministicResult,
        AiExtractionOptions options,
        IAiJobPostingExtractionProvider aiProvider)
        => new(
            new FakeDeterministicProvider(deterministicResult),
            [aiProvider],
            new FakeAiExtractionConfiguration(options),
            NullLogger<CompositeJobPostingExtractionProvider>.Instance);

    private static LlmJobPostingExtractionProvider CreateLlmProvider(FakeChatClient chatClient)
        => new(
            chatClient,
            new FakeAiExtractionConfiguration(new AiExtractionOptions { Enabled = true, Provider = "OpenAI", Model = "gpt-test", TimeoutSeconds = 5 }),
            new LlmJobPostingExtractionPromptFactory(),
            NullLogger<LlmJobPostingExtractionProvider>.Instance);

    private static JobPostingExtractionResult CreateResult(
        ExtractedField<string>? companyName = null,
        ExtractedField<string>? title = null,
        ExtractedField<string>? location = null,
        ExtractedField<WorkArrangement>? workArrangement = null,
        ExtractedField<EmploymentType>? employmentType = null,
        ExtractedField<string>? remotePolicy = null,
        ExtractedCompensation? compensation = null,
        ExtractedField<string>? responsibilities = null,
        ExtractedField<string>? requiredQualifications = null,
        ExtractedField<string>? preferredQualifications = null)
        => new(
            companyName ?? Field<string>(null, ExtractionConfidence.None, ExtractionSource.None, null),
            title ?? Field<string>(null, ExtractionConfidence.None, ExtractionSource.None, null),
            location ?? Field<string>(null, ExtractionConfidence.None, ExtractionSource.None, null),
            workArrangement ?? new ExtractedField<WorkArrangement>(WorkArrangement.Unknown, ExtractionConfidence.None, ExtractionSource.None, null),
            employmentType ?? new ExtractedField<EmploymentType>(EmploymentType.Unknown, ExtractionConfidence.None, ExtractionSource.None, null),
            remotePolicy ?? Field<string>(null, ExtractionConfidence.None, ExtractionSource.None, null),
            compensation ?? new ExtractedCompensation(null, null, null, null, ExtractionConfidence.None, ExtractionSource.None, null),
            responsibilities ?? Field<string>(null, ExtractionConfidence.None, ExtractionSource.None, null),
            requiredQualifications ?? Field<string>(null, ExtractionConfidence.None, ExtractionSource.None, null),
            preferredQualifications ?? Field<string>(null, ExtractionConfidence.None, ExtractionSource.None, null));

    private static ExtractedField<T> Field<T>(T? value, ExtractionConfidence confidence, ExtractionSource source, string? evidence)
        => new(value, confidence, source, evidence);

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

    private sealed class FakeDeterministicProvider(JobPostingExtractionResult result) : IDeterministicJobPostingExtractionProvider
    {
        public string ProviderName => "Deterministic";

        public Task<JobPostingExtractionOutcome> ExtractAsync(JobPostingExtractionRequest request, CancellationToken cancellationToken)
            => Task.FromResult(new JobPostingExtractionOutcome(result, false, false, []));
    }

    private sealed class FakeAiProvider(Func<JobPostingExtractionRequest, AiJobPostingExtractionAttemptResult> extract) : IAiJobPostingExtractionProvider
    {
        public int CallCount { get; private set; }
        public string ProviderName => "OpenAI";

        public Task<AiJobPostingExtractionAttemptResult> ExtractWeakFieldsAsync(JobPostingExtractionRequest request, CancellationToken cancellationToken)
        {
            CallCount++;
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(extract(request));
        }
    }

    private sealed class FakeAiExtractionConfiguration(AiExtractionOptions options) : IAiExtractionConfiguration
    {
        public AiExtractionOptions GetCurrent() => options;

        public bool IsApiKeyConfigured() => !string.IsNullOrWhiteSpace(options.ApiKey) || options.Enabled is false;
    }

    private sealed class FakeChatClient(string responseText) : IChatClient
    {
        public List<ChatMessage> Messages { get; } = [];

        public Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
        {
            Messages.AddRange(messages);
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(new ChatResponse(new ChatMessage(ChatRole.Assistant, responseText)));
        }

        public async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
            IEnumerable<ChatMessage> messages,
            ChatOptions? options = null,
            [EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            await Task.CompletedTask;
            yield break;
        }

        public object? GetService(Type serviceType, object? serviceKey = null) => null;

        public void Dispose()
        {
        }
    }

    private sealed class FakeOpportunityStore : IOpportunityStore
    {
        public List<Opportunity> AddedOpportunities { get; } = [];

        public Task AddAsync(Opportunity opportunity, CancellationToken cancellationToken)
        {
            AddedOpportunities.Add(opportunity);
            return Task.CompletedTask;
        }

        public Task<IApplicationTransaction> BeginTransactionAsync(CancellationToken cancellationToken)
            => Task.FromResult<IApplicationTransaction>(new FakeTransaction());

        public Task<Opportunity?> FindByContentHashAsync(string contentHash, CancellationToken cancellationToken)
            => Task.FromResult<Opportunity?>(null);

        public Task<Opportunity?> FindOtherByContentHashAsync(Guid opportunityId, string contentHash, CancellationToken cancellationToken)
            => Task.FromResult<Opportunity?>(null);

        public Task<Opportunity?> GetByIdAsync(Guid opportunityId, CancellationToken cancellationToken)
            => Task.FromResult<Opportunity?>(null);

        public Task<IReadOnlyList<OpportunitySummaryDto>> GetAllSummariesAsync(CancellationToken cancellationToken)
            => Task.FromResult<IReadOnlyList<OpportunitySummaryDto>>([]);

        public Task<OpportunityDetailsDto?> GetDetailsAsync(Guid opportunityId, CancellationToken cancellationToken)
            => Task.FromResult<OpportunityDetailsDto?>(null);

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

    private sealed class FakeCareerProfileStore(CareerProfile profile) : ICareerProfileStore
    {
        public Task<CareerProfile> GetActiveAsync(CancellationToken cancellationToken) => Task.FromResult(profile);
    }

    private sealed class FakeSystemClock(DateTimeOffset utcNow) : ISystemClock
    {
        public DateTimeOffset UtcNow { get; } = utcNow;
    }
}
