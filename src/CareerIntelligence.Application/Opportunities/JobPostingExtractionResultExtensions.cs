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
        AddIfFallbackCandidate(fields, JobPostingField.EmploymentType, result.EmploymentType.Confidence, fallbackThreshold);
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
            MergeEmploymentType(deterministic.EmploymentType, ai.EmploymentType),
            MergeField(deterministic.RemotePolicyText, ai.RemotePolicyText),
            MergeCompensation(deterministic.Compensation, ai.Compensation),
            MergeField(deterministic.Responsibilities, ai.Responsibilities),
            MergeField(deterministic.RequiredQualifications, ai.RequiredQualifications),
            MergeField(deterministic.PreferredQualifications, ai.PreferredQualifications));

    public static JobPostingExtractionResult MergeWithMetadataHints(
        this JobPostingExtractionResult extracted,
        JobPageMetadataHints? metadataHints)
    {
        if (metadataHints is null)
        {
            return extracted;
        }

        return new JobPostingExtractionResult(
            PreferHint(metadataHints.CompanyName, extracted.CompanyName),
            PreferHint(metadataHints.Title, extracted.Title),
            PreferHint(metadataHints.Location, extracted.Location),
            PreferHint(metadataHints.WorkArrangement, extracted.WorkArrangement),
            PreferHint(metadataHints.EmploymentType, extracted.EmploymentType),
            extracted.RemotePolicyText,
            extracted.Compensation,
            extracted.Responsibilities,
            extracted.RequiredQualifications,
            extracted.PreferredQualifications);
    }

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
            requestedFields.Contains(JobPostingField.EmploymentType) ? result.EmploymentType : EmptyEmploymentTypeField(),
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

    private static ExtractedField<EmploymentType> MergeEmploymentType(
        ExtractedField<EmploymentType> deterministic,
        ExtractedField<EmploymentType> ai)
    {
        if (deterministic.Confidence == ExtractionConfidence.High)
        {
            return deterministic;
        }

        if (ai.Confidence == ExtractionConfidence.None || ai.Value == EmploymentType.Unknown)
        {
            return deterministic;
        }

        return ai.Confidence > deterministic.Confidence ? ai : deterministic;
    }

    private static ExtractedCompensation MergeCompensation(ExtractedCompensation deterministic, ExtractedCompensation ai)
    {
        return new ExtractedCompensation(
            MergeField(deterministic.CompensationText, ai.CompensationText),
            MergeDecimalField(deterministic.MinimumBaseSalary, ai.MinimumBaseSalary),
            MergeDecimalField(deterministic.MaximumBaseSalary, ai.MaximumBaseSalary),
            MergeField(deterministic.Currency, ai.Currency));
    }

    private static bool HasCompensationValue(ExtractedCompensation compensation)
        => !string.IsNullOrWhiteSpace(compensation.CompensationText.Value)
            || compensation.MinimumBaseSalary.Confidence != ExtractionConfidence.None
            || compensation.MaximumBaseSalary.Confidence != ExtractionConfidence.None
            || !string.IsNullOrWhiteSpace(compensation.Currency.Value);

    private static ExtractedField<decimal> MergeDecimalField(ExtractedField<decimal> deterministic, ExtractedField<decimal> ai)
    {
        if (deterministic.Confidence == ExtractionConfidence.High)
        {
            return deterministic;
        }

        if (ai.Confidence == ExtractionConfidence.None || ai.Value <= 0)
        {
            return deterministic;
        }

        return ai.Confidence > deterministic.Confidence ? ai : deterministic;
    }

    private static ExtractedField<T> EmptyField<T>()
        => new(default, ExtractionConfidence.None, ExtractionSource.None, null);

    private static ExtractedField<T> PreferHint<T>(ExtractedField<T>? hint, ExtractedField<T> extracted)
    {
        if (hint is null)
        {
            return extracted;
        }

        if (hint.Confidence == ExtractionConfidence.High)
        {
            return hint;
        }

        return hint.Confidence > extracted.Confidence ? hint : extracted;
    }

    private static ExtractedField<WorkArrangement> EmptyWorkArrangementField()
        => new(WorkArrangement.Unknown, ExtractionConfidence.None, ExtractionSource.None, null);

    private static ExtractedField<EmploymentType> EmptyEmploymentTypeField()
        => new(EmploymentType.Unknown, ExtractionConfidence.None, ExtractionSource.None, null);

    private static ExtractedCompensation EmptyCompensation()
        => new(
            EmptyField<string>(),
            new ExtractedField<decimal>(default, ExtractionConfidence.None, ExtractionSource.None, null),
            new ExtractedField<decimal>(default, ExtractionConfidence.None, ExtractionSource.None, null),
            EmptyField<string>());
}
