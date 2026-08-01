using System.Runtime.CompilerServices;
using CareerIntelligence.Application.Opportunities;
using CareerIntelligence.Infrastructure.AI;
using FluentAssertions;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;

namespace CareerIntelligence.Infrastructure.Tests;

public sealed class AiInfrastructureConfigurationTests
{
    [Fact]
    public async Task Settings_service_projects_configuration_without_exposing_secret()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddCareerIntelligenceAi(new TestConfiguration(new Dictionary<string, string?>
        {
            [$"{AiExtractionOptions.SectionName}:Enabled"] = "true",
            [$"{AiExtractionOptions.SectionName}:Provider"] = "OpenAI",
            [$"{AiExtractionOptions.SectionName}:Model"] = "gpt-5-mini",
            [$"{AiExtractionOptions.SectionName}:TimeoutSeconds"] = "45",
            [$"{AiExtractionOptions.SectionName}:FallbackThreshold"] = "Low",
            [$"{AiExtractionOptions.SectionName}:ApiKey"] = "secret-value"
        }));

        await using var scope = services.BuildServiceProvider().CreateAsyncScope();
        var settings = await scope.ServiceProvider.GetRequiredService<IAiExtractionSettingsService>().GetAsync(CancellationToken.None);

        settings.Enabled.Should().BeTrue();
        settings.Provider.Should().Be("OpenAI");
        settings.Model.Should().Be("gpt-5-mini");
        settings.TimeoutSeconds.Should().Be(45);
        settings.ProviderStatus.Status.Should().Be(AiProviderStatus.Configured);
        settings.ProviderStatus.ApiKeyConfigured.Should().BeTrue();
        settings.RequiresRestart.Should().BeTrue();
    }

    [Fact]
    public async Task Health_check_returns_disabled_without_calling_provider()
    {
        var healthCheck = CreateHealthCheck(
            new AiExtractionOptions { Enabled = false },
            apiKeyConfigured: false,
            new RecordingChatClient());

        var result = await healthCheck.CheckAsync(CancellationToken.None);

        result.Status.Should().Be(AiProviderStatus.Disabled);
        result.Message.Should().Be("AI extraction is disabled.");
    }

    [Fact]
    public async Task Health_check_returns_misconfigured_without_calling_provider()
    {
        var chatClient = new RecordingChatClient();
        var healthCheck = CreateHealthCheck(
            new AiExtractionOptions { Enabled = true, Provider = "OpenAI", TimeoutSeconds = 30 },
            apiKeyConfigured: false,
            chatClient);

        var result = await healthCheck.CheckAsync(CancellationToken.None);

        result.Status.Should().Be(AiProviderStatus.Misconfigured);
        chatClient.CallCount.Should().Be(0);
    }

    [Fact]
    public async Task Health_check_reports_available_when_provider_responds()
    {
        var chatClient = new RecordingChatClient(responseText: "OK");
        var healthCheck = CreateHealthCheck(
            new AiExtractionOptions { Enabled = true, Provider = "OpenAI", Model = "gpt-5-mini", TimeoutSeconds = 5 },
            apiKeyConfigured: true,
            chatClient);

        var result = await healthCheck.CheckAsync(CancellationToken.None);

        result.Status.Should().Be(AiProviderStatus.Available);
        result.Message.Should().Be("Connection successful.");
        result.Duration.Should().NotBeNull();
        chatClient.CallCount.Should().Be(1);
    }

    [Fact]
    public async Task Health_check_reports_unavailable_when_provider_throws()
    {
        var chatClient = new RecordingChatClient(throwOnResponse: new InvalidOperationException("boom"));
        var healthCheck = CreateHealthCheck(
            new AiExtractionOptions { Enabled = true, Provider = "OpenAI", Model = "gpt-5-mini", TimeoutSeconds = 5 },
            apiKeyConfigured: true,
            chatClient);

        var result = await healthCheck.CheckAsync(CancellationToken.None);

        result.Status.Should().Be(AiProviderStatus.Unavailable);
        result.Message.Should().Be("The provider could not be reached.");
    }

    [Fact]
    public void AddCareerIntelligenceAi_registers_chat_client_only_when_configuration_is_actionable()
    {
        var services = new ServiceCollection();
        var configuration = new TestConfiguration(new Dictionary<string, string?>
        {
            [$"{AiExtractionOptions.SectionName}:Enabled"] = "true",
            [$"{AiExtractionOptions.SectionName}:Provider"] = "OpenAI",
            [$"{AiExtractionOptions.SectionName}:Model"] = "gpt-5-mini",
            [$"{AiExtractionOptions.SectionName}:TimeoutSeconds"] = "30",
            [$"{AiExtractionOptions.SectionName}:FallbackThreshold"] = "Low",
            [$"{AiExtractionOptions.SectionName}:ApiKey"] = "secret-value"
        });

        services.AddLogging();
        services.AddCareerIntelligenceAi(configuration);
        using var provider = services.BuildServiceProvider();

        provider.GetService<IChatClient>().Should().NotBeNull();
        provider.GetService<IAiJobPostingExtractionProvider>().Should().NotBeNull();
    }

    [Fact]
    public void AddCareerIntelligenceAi_skips_chat_client_when_configuration_is_incomplete()
    {
        var services = new ServiceCollection();
        var configuration = new TestConfiguration(new Dictionary<string, string?>
        {
            [$"{AiExtractionOptions.SectionName}:Enabled"] = "true",
            [$"{AiExtractionOptions.SectionName}:Provider"] = "OpenAI",
            [$"{AiExtractionOptions.SectionName}:TimeoutSeconds"] = "30"
        });

        services.AddLogging();
        services.AddCareerIntelligenceAi(configuration);
        using var provider = services.BuildServiceProvider();

        provider.GetService<IChatClient>().Should().BeNull();
        provider.GetService<IAiJobPostingExtractionProvider>().Should().BeNull();
    }

    private static IAiProviderHealthCheck CreateHealthCheck(
        AiExtractionOptions options,
        bool apiKeyConfigured,
        IChatClient chatClient)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IAiExtractionConfiguration>(new TestAiExtractionConfiguration(options, apiKeyConfigured));
        services.AddSingleton(chatClient);
        services.AddSingleton<IEnumerable<IChatClient>>(sp => [sp.GetRequiredService<IChatClient>()]);
        services.AddScoped<IAiProviderHealthCheck, OpenAiProviderHealthCheck>();

        return services.BuildServiceProvider().GetRequiredService<IAiProviderHealthCheck>();
    }

    private sealed class TestAiExtractionConfiguration(AiExtractionOptions options, bool apiKeyConfigured) : IAiExtractionConfiguration
    {
        public AiExtractionOptions GetCurrent() => options;

        public bool IsApiKeyConfigured() => apiKeyConfigured;
    }

    private sealed class RecordingChatClient(string responseText = "OK", Exception? throwOnResponse = null) : IChatClient
    {
        public int CallCount { get; private set; }

        public Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
        {
            CallCount++;

            if (throwOnResponse is not null)
            {
                throw throwOnResponse;
            }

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

    private sealed class TestConfiguration(Dictionary<string, string?> values) : Microsoft.Extensions.Configuration.IConfiguration
    {
        public string? this[string key]
        {
            get => values.TryGetValue(key, out var value) ? value : null;
            set => values[key] = value;
        }

        public IEnumerable<Microsoft.Extensions.Configuration.IConfigurationSection> GetChildren()
            => [];

        public Microsoft.Extensions.Primitives.IChangeToken GetReloadToken()
            => NoopChangeToken.Instance;

        public Microsoft.Extensions.Configuration.IConfigurationSection GetSection(string key)
            => new TestConfigurationSection(values, key);
    }

    private sealed class TestConfigurationSection(
        Dictionary<string, string?> values,
        string path) : Microsoft.Extensions.Configuration.IConfigurationSection
    {
        public string? this[string key]
        {
            get => values.TryGetValue(Combine(path, key), out var value) ? value : null;
            set => values[Combine(path, key)] = value;
        }

        public string Key => path.Split(':').Last();

        public string Path => path;

        public string? Value
        {
            get => values.TryGetValue(path, out var value) ? value : null;
            set => values[path] = value;
        }

        public IEnumerable<Microsoft.Extensions.Configuration.IConfigurationSection> GetChildren()
            => [];

        public Microsoft.Extensions.Primitives.IChangeToken GetReloadToken()
            => NoopChangeToken.Instance;

        public Microsoft.Extensions.Configuration.IConfigurationSection GetSection(string key)
            => new TestConfigurationSection(values, Combine(path, key));

        private static string Combine(string left, string right)
            => string.IsNullOrWhiteSpace(left) ? right : $"{left}:{right}";
    }

    private sealed class NoopChangeToken : Microsoft.Extensions.Primitives.IChangeToken
    {
        public static NoopChangeToken Instance { get; } = new();

        public bool HasChanged => false;

        public bool ActiveChangeCallbacks => false;

        public IDisposable RegisterChangeCallback(Action<object?> callback, object? state)
            => NoopDisposable.Instance;
    }

    private sealed class NoopDisposable : IDisposable
    {
        public static NoopDisposable Instance { get; } = new();

        public void Dispose()
        {
        }
    }
}
