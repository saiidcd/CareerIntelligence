using CareerIntelligence.Application.Opportunities;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace CareerIntelligence.Infrastructure.WebIngestion;

internal static class AddJobPageIngestionExtensions
{
    internal const string HttpClientName = "JobPageRetriever";

    public static IServiceCollection AddJobPageIngestion(this IServiceCollection services, IConfiguration configuration)
    {
        var options = BindOptions(configuration.GetSection(JobPageRetrievalOptions.SectionName));
        JobPageRetrievalOptionsRules.Validate(options);

        services.AddSingleton(options);
        services.AddSingleton<IHostAddressResolver, SystemHostAddressResolver>();
        services.AddScoped<IJobPageContentExtractor, JobPageContentExtractor>();
        services.AddScoped<IJobPostingUrlIngestionService, JobPostingUrlIngestionService>();

        services.AddHttpClient<IWebPageRetriever, JobPageRetriever>(client =>
        {
            client.Timeout = Timeout.InfiniteTimeSpan;
            client.DefaultRequestHeaders.UserAgent.ParseAdd("CareerIntelligence/1.0 JobPostingRetriever");
        }).ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
        {
            AllowAutoRedirect = false,
            UseCookies = false,
            AutomaticDecompression = System.Net.DecompressionMethods.GZip
                | System.Net.DecompressionMethods.Deflate
                | System.Net.DecompressionMethods.Brotli,
            PreAuthenticate = false,
            Credentials = null,
            DefaultProxyCredentials = null
        });

        return services;
    }

    private static JobPageRetrievalOptions BindOptions(IConfiguration configuration)
    {
        var timeoutSeconds = 15;
        var maximumResponseBytes = 2_000_000;
        var maximumRedirects = 5;
        var minimumExtractedTextLength = 100;
        string? debugDumpDirectory = null;

        if (int.TryParse(configuration["TimeoutSeconds"], out var configuredTimeoutSeconds))
        {
            timeoutSeconds = configuredTimeoutSeconds;
        }

        if (int.TryParse(configuration["MaximumResponseBytes"], out var configuredMaximumResponseBytes))
        {
            maximumResponseBytes = configuredMaximumResponseBytes;
        }

        if (int.TryParse(configuration["MaximumRedirects"], out var configuredMaximumRedirects))
        {
            maximumRedirects = configuredMaximumRedirects;
        }

        if (int.TryParse(configuration["MinimumExtractedTextLength"], out var configuredMinimumExtractedTextLength))
        {
            minimumExtractedTextLength = configuredMinimumExtractedTextLength;
        }

        if (!string.IsNullOrWhiteSpace(configuration["DebugDumpDirectory"]))
        {
            debugDumpDirectory = configuration["DebugDumpDirectory"];
        }

        return new JobPageRetrievalOptions
        {
            TimeoutSeconds = timeoutSeconds,
            MaximumResponseBytes = maximumResponseBytes,
            MaximumRedirects = maximumRedirects,
            MinimumExtractedTextLength = minimumExtractedTextLength,
            DebugDumpDirectory = debugDumpDirectory
        };
    }
}
