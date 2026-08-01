using System.Diagnostics;
using System.Text.Json;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;
using CareerIntelligence.Domain;

namespace CareerIntelligence.Application.Opportunities;

public sealed class LlmJobPostingExtractionProvider(
    IChatClient chatClient,
    IAiExtractionConfiguration configuration,
    LlmJobPostingExtractionPromptFactory promptFactory,
    ILogger<LlmJobPostingExtractionProvider> logger) : IAiJobPostingExtractionProvider
{
    private const int MaxEvidenceLength = 180;
    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = true
    };

    public string ProviderName => "OpenAI";

    public async Task<AiJobPostingExtractionAttemptResult> ExtractWeakFieldsAsync(
        JobPostingExtractionRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var requestedFields = request.RequestedFields;
        if (requestedFields is null || requestedFields.Count == 0)
        {
            return AiJobPostingExtractionAttemptResult.Success(JobPostingExtractionResult.Empty);
        }

        var stopwatch = Stopwatch.StartNew();
        var options = configuration.GetCurrent();
        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(options.GetTimeout());

        try
        {
            var messages = new[]
            {
                new ChatMessage(ChatRole.System, promptFactory.BuildSystemPrompt()),
                new ChatMessage(new ChatRole("developer"), promptFactory.BuildDeveloperPrompt(requestedFields)),
                new ChatMessage(ChatRole.User, request.RawPostingText)
            };

            var chatOptions = new ChatOptions
            {
                ModelId = options.Model,
                Temperature = 0,
                ResponseFormat = ChatResponseFormat.ForJsonSchema<LlmJobPostingExtractionTransport>(
                    SerializerOptions,
                    schemaName: "job_posting_extraction_transport",
                    schemaDescription: "Structured extraction proposal for weak job-posting fields.")
            };

            var response = await chatClient.GetResponseAsync(messages, chatOptions, timeoutCts.Token);
            var transport = JsonSerializer.Deserialize<LlmJobPostingExtractionTransport>(response.Text, SerializerOptions);
            if (transport is null)
            {
                return Fail("AI provider returned an empty extraction payload.", requestedFields, stopwatch.Elapsed);
            }

            var result = ValidateAndConvert(transport, request);

            logger.LogInformation(
                "AI extraction provider {ProviderName} succeeded in {ElapsedMilliseconds} ms for fields: {RequestedFields}.",
                ProviderName,
                stopwatch.ElapsedMilliseconds,
                requestedFields);

            return AiJobPostingExtractionAttemptResult.Success(result);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return Fail("AI extraction timed out.", requestedFields, stopwatch.Elapsed, "timeout");
        }
        catch (JsonException)
        {
            return Fail("AI extraction returned invalid JSON.", requestedFields, stopwatch.Elapsed, "invalid_json");
        }
        catch (ApplicationValidationException ex)
        {
            return Fail(ex.Message, requestedFields, stopwatch.Elapsed, "validation_failed");
        }
        catch (Exception ex)
        {
            logger.LogError(
                ex,
                "AI extraction provider {ProviderName} failed after {ElapsedMilliseconds} ms for fields: {RequestedFields}.",
                ProviderName,
                stopwatch.ElapsedMilliseconds,
                requestedFields);

            return AiJobPostingExtractionAttemptResult.Failure(
                JobPostingExtractionResultExtensions.CreateAiUnavailableWarning());
        }
    }

    private AiJobPostingExtractionAttemptResult Fail(
        string reason,
        IReadOnlySet<JobPostingField> requestedFields,
        TimeSpan elapsed,
        string category = "provider_error")
    {
        logger.LogWarning(
            "AI extraction provider {ProviderName} failed with category {FailureCategory} after {ElapsedMilliseconds} ms for fields: {RequestedFields}.",
            ProviderName,
            category,
            elapsed.TotalMilliseconds,
            requestedFields);

        logger.LogDebug("AI extraction failure detail: {Reason}", reason);

        return AiJobPostingExtractionAttemptResult.Failure(
            JobPostingExtractionResultExtensions.CreateAiUnavailableWarning());
    }

    private static JobPostingExtractionResult ValidateAndConvert(
        LlmJobPostingExtractionTransport transport,
        JobPostingExtractionRequest request)
    {
        var requested = request.RequestedFields ?? throw new ApplicationValidationException("Requested fields are required for AI fallback.");
        var sourceText = request.RawPostingText;

        EnsureRequestedFieldCompliance(transport, requested);

        var company = ConvertStringField(transport.CompanyName, JobPostingField.CompanyName, sourceText, 200);
        var title = ConvertStringField(transport.Title, JobPostingField.Title, sourceText, 250);
        var location = ConvertStringField(transport.Location, JobPostingField.Location, sourceText, 250);
        var workArrangement = ConvertWorkArrangementField(transport.WorkArrangement, sourceText);
        var remotePolicy = ConvertStringField(transport.RemotePolicyText, JobPostingField.RemotePolicyText, sourceText, 1200);
        var compensation = ConvertCompensation(transport.Compensation, sourceText);
        var responsibilities = ConvertStringField(transport.Responsibilities, JobPostingField.Responsibilities, sourceText, 12000);
        var requiredQualifications = ConvertStringField(transport.RequiredQualifications, JobPostingField.RequiredQualifications, sourceText, 12000);
        var preferredQualifications = ConvertStringField(transport.PreferredQualifications, JobPostingField.PreferredQualifications, sourceText, 12000);

        return new JobPostingExtractionResult(
            company,
            title,
            location,
            workArrangement,
            remotePolicy,
            compensation,
            responsibilities,
            requiredQualifications,
            preferredQualifications).FilterToRequestedFields(requested);
    }

    private static void EnsureRequestedFieldCompliance(
        LlmJobPostingExtractionTransport transport,
        IReadOnlySet<JobPostingField> requestedFields)
    {
        EnsureAllowed(requestedFields.Contains(JobPostingField.CompanyName), transport.CompanyName, "companyName");
        EnsureAllowed(requestedFields.Contains(JobPostingField.Title), transport.Title, "title");
        EnsureAllowed(requestedFields.Contains(JobPostingField.Location), transport.Location, "location");
        EnsureAllowed(requestedFields.Contains(JobPostingField.WorkArrangement), transport.WorkArrangement, "workArrangement");
        EnsureAllowed(requestedFields.Contains(JobPostingField.RemotePolicyText), transport.RemotePolicyText, "remotePolicyText");
        EnsureAllowed(requestedFields.Contains(JobPostingField.Responsibilities), transport.Responsibilities, "responsibilities");
        EnsureAllowed(requestedFields.Contains(JobPostingField.RequiredQualifications), transport.RequiredQualifications, "requiredQualifications");
        EnsureAllowed(requestedFields.Contains(JobPostingField.PreferredQualifications), transport.PreferredQualifications, "preferredQualifications");

        if (!requestedFields.Contains(JobPostingField.Compensation) && transport.Compensation?.HasAnyValue() == true)
        {
            throw new ApplicationValidationException("AI extraction returned an unrequested compensation field.");
        }
    }

    private static void EnsureAllowed(bool allowed, LlmExtractedFieldTransport? field, string fieldName)
    {
        if (!allowed && field?.HasAnyValue() == true)
        {
            throw new ApplicationValidationException($"AI extraction returned an unrequested {fieldName} field.");
        }
    }

    private static ExtractedField<string> ConvertStringField(
        LlmExtractedFieldTransport? field,
        JobPostingField jobPostingField,
        string sourceText,
        int maxLength)
    {
        if (field is null || string.IsNullOrWhiteSpace(field.Value))
        {
            return new ExtractedField<string>(null, ParseConfidence(field?.Confidence), ExtractionSource.None, null);
        }

        if (field.Value.Length > maxLength)
        {
            throw new ApplicationValidationException($"AI extraction returned an excessively long {jobPostingField} value.");
        }

        var evidence = ValidateEvidence(field.Evidence, sourceText);
        var confidence = ParseConfidence(field.Confidence);
        return new ExtractedField<string>(field.Value.Trim(), confidence, ExtractionSource.ArtificialIntelligence, evidence);
    }

    private static ExtractedField<WorkArrangement> ConvertWorkArrangementField(
        LlmExtractedFieldTransport? field,
        string sourceText)
    {
        var confidence = ParseConfidence(field?.Confidence);
        if (field is null || string.IsNullOrWhiteSpace(field.Value))
        {
            return new ExtractedField<WorkArrangement>(WorkArrangement.Unknown, confidence, ExtractionSource.None, null);
        }

        if (!TryParseWorkArrangement(field.Value, out var value))
        {
            throw new ApplicationValidationException("AI extraction returned an unknown work-arrangement value.");
        }

        return new ExtractedField<WorkArrangement>(
            value,
            confidence,
            ExtractionSource.ArtificialIntelligence,
            ValidateEvidence(field.Evidence, sourceText));
    }

    private static ExtractedCompensation ConvertCompensation(
        LlmExtractedCompensationTransport? compensation,
        string sourceText)
    {
        var confidence = ParseConfidence(compensation?.Confidence);
        if (compensation is null || !compensation.HasAnyValue())
        {
            return new ExtractedCompensation(null, null, null, null, confidence, ExtractionSource.None, null);
        }

        if (compensation.MinimumBaseSalary is < 0 || compensation.MaximumBaseSalary is < 0)
        {
            throw new ApplicationValidationException("AI extraction returned a negative salary value.");
        }

        if (compensation.MaximumBaseSalary.HasValue
            && compensation.MinimumBaseSalary.HasValue
            && compensation.MaximumBaseSalary.Value < compensation.MinimumBaseSalary.Value)
        {
            throw new ApplicationValidationException("AI extraction returned a salary range with maximum below minimum.");
        }

        if (!string.IsNullOrWhiteSpace(compensation.Currency)
            && (compensation.Currency.Length != 3 || compensation.Currency != compensation.Currency.ToUpperInvariant()))
        {
            throw new ApplicationValidationException("AI extraction returned an invalid currency code.");
        }

        if (!string.IsNullOrWhiteSpace(compensation.CompensationText) && compensation.CompensationText.Length > 1200)
        {
            throw new ApplicationValidationException("AI extraction returned an excessively long compensation text.");
        }

        return new ExtractedCompensation(
            compensation.CompensationText?.Trim(),
            compensation.MinimumBaseSalary,
            compensation.MaximumBaseSalary,
            compensation.Currency?.Trim(),
            confidence,
            ExtractionSource.ArtificialIntelligence,
            ValidateEvidence(compensation.Evidence, sourceText));
    }

    private static ExtractionConfidence ParseConfidence(string? value)
        => value?.Trim() switch
        {
            null or "" => ExtractionConfidence.None,
            "None" => ExtractionConfidence.None,
            "Low" => ExtractionConfidence.Low,
            "Medium" => ExtractionConfidence.Medium,
            "High" => ExtractionConfidence.High,
            _ => throw new ApplicationValidationException("AI extraction returned an unknown confidence label.")
        };

    private static bool TryParseWorkArrangement(string value, out WorkArrangement arrangement)
    {
        arrangement = value.Trim() switch
        {
            "Unknown" => WorkArrangement.Unknown,
            "Remote" => WorkArrangement.Remote,
            "Hybrid" => WorkArrangement.Hybrid,
            "OnSite" or "On-site" => WorkArrangement.OnSite,
            _ => WorkArrangement.Unknown
        };

        return value.Trim() is "Unknown" or "Remote" or "Hybrid" or "OnSite" or "On-site";
    }

    private static string? ValidateEvidence(string? evidence, string sourceText)
    {
        if (string.IsNullOrWhiteSpace(evidence))
        {
            return null;
        }

        var trimmed = evidence.Trim();
        if (trimmed.Length > MaxEvidenceLength)
        {
            throw new ApplicationValidationException("AI extraction returned an excessively long evidence excerpt.");
        }

        var normalizedSource = NormalizeForEvidence(sourceText);
        var normalizedEvidence = NormalizeForEvidence(trimmed);
        if (!normalizedSource.Contains(normalizedEvidence, StringComparison.OrdinalIgnoreCase))
        {
            throw new ApplicationValidationException("AI extraction returned evidence that was not present in the posting.");
        }

        return trimmed;
    }

    private static string NormalizeForEvidence(string value)
        => value.Replace("\r\n", "\n", StringComparison.Ordinal)
            .Replace('\r', '\n')
            .Replace('\u2019', '\'')
            .Replace('\u2018', '\'')
            .Replace('\u2013', '-')
            .Replace('\u2014', '-')
            .Replace('\u00a0', ' ');

    private sealed class LlmJobPostingExtractionTransport
    {
        public LlmExtractedFieldTransport? CompanyName { get; set; }
        public LlmExtractedFieldTransport? Title { get; set; }
        public LlmExtractedFieldTransport? Location { get; set; }
        public LlmExtractedFieldTransport? WorkArrangement { get; set; }
        public LlmExtractedFieldTransport? RemotePolicyText { get; set; }
        public LlmExtractedCompensationTransport? Compensation { get; set; }
        public LlmExtractedFieldTransport? Responsibilities { get; set; }
        public LlmExtractedFieldTransport? RequiredQualifications { get; set; }
        public LlmExtractedFieldTransport? PreferredQualifications { get; set; }
    }

    private sealed class LlmExtractedFieldTransport
    {
        public string? Value { get; set; }
        public string? Confidence { get; set; }
        public string? Evidence { get; set; }

        public bool HasAnyValue()
            => !string.IsNullOrWhiteSpace(Value)
                || !string.IsNullOrWhiteSpace(Confidence)
                || !string.IsNullOrWhiteSpace(Evidence);
    }

    private sealed class LlmExtractedCompensationTransport
    {
        public string? CompensationText { get; set; }
        public decimal? MinimumBaseSalary { get; set; }
        public decimal? MaximumBaseSalary { get; set; }
        public string? Currency { get; set; }
        public string? Confidence { get; set; }
        public string? Evidence { get; set; }

        public bool HasAnyValue()
            => !string.IsNullOrWhiteSpace(CompensationText)
                || MinimumBaseSalary.HasValue
                || MaximumBaseSalary.HasValue
                || !string.IsNullOrWhiteSpace(Currency)
                || !string.IsNullOrWhiteSpace(Confidence)
                || !string.IsNullOrWhiteSpace(Evidence);
    }
}
