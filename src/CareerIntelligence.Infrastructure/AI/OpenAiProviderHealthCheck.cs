using System.ClientModel;
using System.Diagnostics;
using CareerIntelligence.Application.Opportunities;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;

namespace CareerIntelligence.Infrastructure.AI;

internal sealed class OpenAiProviderHealthCheck(
    IEnumerable<IChatClient> chatClients,
    IAiExtractionConfiguration configuration,
    ILogger<OpenAiProviderHealthCheck> logger) : IAiProviderHealthCheck
{
    public async Task<AiProviderHealthResult> CheckAsync(CancellationToken cancellationToken)
    {
        var options = configuration.GetCurrent();
        var assessment = AiExtractionConfigurationRules.Assess(options, configuration.IsApiKeyConfigured());

        if (assessment.Status is AiProviderStatus.Disabled or AiProviderStatus.Misconfigured)
        {
            return new AiProviderHealthResult(
                assessment.Status,
                assessment.Provider,
                assessment.Model,
                null,
                assessment.Message);
        }

        var chatClient = chatClients.FirstOrDefault();
        if (chatClient is null)
        {
            return new AiProviderHealthResult(
                AiProviderStatus.Unavailable,
                assessment.Provider,
                assessment.Model,
                null,
                "The configured provider is not available in this application.");
        }

        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(options.GetTimeout());

        var stopwatch = Stopwatch.StartNew();

        try
        {
            await chatClient.GetResponseAsync(
                [new ChatMessage(ChatRole.User, "Reply with the single word OK.")],
                new ChatOptions
                {
                    ModelId = assessment.Model,
                    Temperature = 0
                },
                timeoutCts.Token);

            logger.LogInformation(
                "AI provider health check succeeded for provider {ProviderName} and model {ModelId} in {ElapsedMilliseconds} ms.",
                assessment.Provider,
                assessment.Model,
                stopwatch.ElapsedMilliseconds);

            return new AiProviderHealthResult(
                AiProviderStatus.Available,
                assessment.Provider,
                assessment.Model,
                stopwatch.Elapsed,
                "Connection successful.");
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(
                "AI provider health check timed out for provider {ProviderName} and model {ModelId} after {ElapsedMilliseconds} ms.",
                assessment.Provider,
                assessment.Model,
                stopwatch.ElapsedMilliseconds);

            return new AiProviderHealthResult(
                AiProviderStatus.Unavailable,
                assessment.Provider,
                assessment.Model,
                stopwatch.Elapsed,
                "The provider could not be reached.");
        }
        catch (ClientResultException ex) when (ex.Status is 401 or 403)
        {
            logger.LogWarning(
                ex,
                "AI provider health check failed with authentication-style status {StatusCode} for provider {ProviderName} and model {ModelId}.",
                ex.Status,
                assessment.Provider,
                assessment.Model);

            return new AiProviderHealthResult(
                AiProviderStatus.Unavailable,
                assessment.Provider,
                assessment.Model,
                stopwatch.Elapsed,
                "The API key or model may be invalid.");
        }
        catch (ClientResultException ex) when (ex.Status is 404)
        {
            logger.LogWarning(
                ex,
                "AI provider health check failed with model-style status {StatusCode} for provider {ProviderName} and model {ModelId}.",
                ex.Status,
                assessment.Provider,
                assessment.Model);

            return new AiProviderHealthResult(
                AiProviderStatus.Unavailable,
                assessment.Provider,
                assessment.Model,
                stopwatch.Elapsed,
                "The API key or model may be invalid.");
        }
        catch (ClientResultException ex) when (ex.Status is 429)
        {
            logger.LogWarning(
                ex,
                "AI provider health check was rate limited for provider {ProviderName} and model {ModelId}.",
                assessment.Provider,
                assessment.Model);

            return new AiProviderHealthResult(
                AiProviderStatus.Unavailable,
                assessment.Provider,
                assessment.Model,
                stopwatch.Elapsed,
                "The provider could not be reached.");
        }
        catch (Exception ex)
        {
            logger.LogWarning(
                ex,
                "AI provider health check failed for provider {ProviderName} and model {ModelId} after {ElapsedMilliseconds} ms.",
                assessment.Provider,
                assessment.Model,
                stopwatch.ElapsedMilliseconds);

            return new AiProviderHealthResult(
                AiProviderStatus.Unavailable,
                assessment.Provider,
                assessment.Model,
                stopwatch.Elapsed,
                "The provider could not be reached.");
        }
    }
}
