using CareerIntelligence.Domain;

namespace CareerIntelligence.Application.Opportunities;

internal static class JobPostingExtractionResultExtensions
{
    public static IReadOnlySet<JobPostingField> GetFallbackCandidates(
        this JobPostingExtractionResult result,
        ExtractionConfidence fallbackThreshold)
    {
        var fields = new HashSet<JobPostingField>();

        AddIfFallbackCandidate(fields, JobPostingField.CompanyName, result.CompanyName.Confidence, fallbackThreshold);
        AddIfFallbackCandidate(fields, JobPostingField.Title, result.Title.Confidence, fallbackThreshold);
        AddIfFallbackCandidate(fields, JobPostingField.Location, result.Location.Confidence, fallbackThreshold);
        AddIfFallbackCandidate(fields, JobPostingField.WorkArrangement, result.WorkArrangement.Confidence, fallbackThreshold);
        AddIfFallbackCandidate(fields, JobPostingField.RemotePolicyText, result.RemotePolicyText.Confidence, fallbackThreshold);
        AddIfFallbackCandidate(fields, JobPostingField.Compensation, result.Compensation.Confidence, fallbackThreshold);
        AddIfFallbackCandidate(fields, JobPostingField.Responsibilities, result.Responsibilities.Confidence, fallbackThreshold);
        AddIfFallbackCandidate(fields, JobPostingField.RequiredQualifications, result.RequiredQualifications.Confidence, fallbackThreshold);
        AddIfFallbackCandidate(fields, JobPostingField.PreferredQualifications, result.PreferredQualifications.Confidence, fallbackThreshold);

        return fields;
    }

    public static JobPostingExtractionResult MergeWithAiFallback(
        this JobPostingExtractionResult deterministic,
        JobPostingExtractionResult ai)
        => new(
            MergeField(deterministic.CompanyName, ai.CompanyName),
            MergeField(deterministic.Title, ai.Title),
            MergeField(deterministic.Location, ai.Location),
            MergeWorkArrangement(deterministic.WorkArrangement, ai.WorkArrangement),
            MergeField(deterministic.RemotePolicyText, ai.RemotePolicyText),
            MergeCompensation(deterministic.Compensation, ai.Compensation),
            MergeField(deterministic.Responsibilities, ai.Responsibilities),
            MergeField(deterministic.RequiredQualifications, ai.RequiredQualifications),
            MergeField(deterministic.PreferredQualifications, ai.PreferredQualifications));

    public static JobPostingExtractionResult FilterToRequestedFields(
        this JobPostingExtractionResult result,
        IReadOnlySet<JobPostingField>? requestedFields)
    {
        if (requestedFields is null || requestedFields.Count == 0)
        {
            return result;
        }

        return new JobPostingExtractionResult(
            requestedFields.Contains(JobPostingField.CompanyName) ? result.CompanyName : EmptyField<string>(),
            requestedFields.Contains(JobPostingField.Title) ? result.Title : EmptyField<string>(),
            requestedFields.Contains(JobPostingField.Location) ? result.Location : EmptyField<string>(),
            requestedFields.Contains(JobPostingField.WorkArrangement) ? result.WorkArrangement : EmptyWorkArrangementField(),
            requestedFields.Contains(JobPostingField.RemotePolicyText) ? result.RemotePolicyText : EmptyField<string>(),
            requestedFields.Contains(JobPostingField.Compensation) ? result.Compensation : EmptyCompensation(),
            requestedFields.Contains(JobPostingField.Responsibilities) ? result.Responsibilities : EmptyField<string>(),
            requestedFields.Contains(JobPostingField.RequiredQualifications) ? result.RequiredQualifications : EmptyField<string>(),
            requestedFields.Contains(JobPostingField.PreferredQualifications) ? result.PreferredQualifications : EmptyField<string>());
    }

    public static JobPostingExtractionWarning CreateAiUnavailableWarning()
        => new(
            JobPostingExtractionWarningCode.AiUnavailable,
            "AI-assisted extraction was unavailable. Deterministic results are shown.");

    public static JobPostingExtractionWarning CreateAiNotConfiguredWarning()
        => new(
            JobPostingExtractionWarningCode.AiNotConfigured,
            "AI-assisted extraction is enabled but not fully configured. Deterministic results are shown.");

    private static void AddIfFallbackCandidate(
        ISet<JobPostingField> fields,
        JobPostingField field,
        ExtractionConfidence confidence,
        ExtractionConfidence threshold)
    {
        if (confidence <= threshold)
        {
            fields.Add(field);
        }
    }

    private static ExtractedField<T> MergeField<T>(ExtractedField<T> deterministic, ExtractedField<T> ai)
    {
        if (deterministic.Confidence == ExtractionConfidence.High)
        {
            return deterministic;
        }

        if (ai.Confidence == ExtractionConfidence.None || EqualityComparer<T?>.Default.Equals(ai.Value, default))
        {
            return deterministic;
        }

        return ai.Confidence > deterministic.Confidence ? ai : deterministic;
    }

    private static ExtractedField<WorkArrangement> MergeWorkArrangement(
        ExtractedField<WorkArrangement> deterministic,
        ExtractedField<WorkArrangement> ai)
    {
        if (deterministic.Confidence == ExtractionConfidence.High)
        {
            return deterministic;
        }

        if (ai.Confidence == ExtractionConfidence.None || ai.Value == WorkArrangement.Unknown)
        {
            return deterministic;
        }

        return ai.Confidence > deterministic.Confidence ? ai : deterministic;
    }

    private static ExtractedCompensation MergeCompensation(ExtractedCompensation deterministic, ExtractedCompensation ai)
    {
        if (deterministic.Confidence == ExtractionConfidence.High)
        {
            return deterministic;
        }

        if (ai.Confidence == ExtractionConfidence.None || !HasCompensationValue(ai))
        {
            return deterministic;
        }

        return ai.Confidence > deterministic.Confidence ? ai : deterministic;
    }

    private static bool HasCompensationValue(ExtractedCompensation compensation)
        => !string.IsNullOrWhiteSpace(compensation.CompensationText)
            || compensation.MinimumBaseSalary.HasValue
            || compensation.MaximumBaseSalary.HasValue
            || !string.IsNullOrWhiteSpace(compensation.Currency);

    private static ExtractedField<T> EmptyField<T>()
        => new(default, ExtractionConfidence.None, ExtractionSource.None, null);

    private static ExtractedField<WorkArrangement> EmptyWorkArrangementField()
        => new(WorkArrangement.Unknown, ExtractionConfidence.None, ExtractionSource.None, null);

    private static ExtractedCompensation EmptyCompensation()
        => new(null, null, null, null, ExtractionConfidence.None, ExtractionSource.None, null);
}
