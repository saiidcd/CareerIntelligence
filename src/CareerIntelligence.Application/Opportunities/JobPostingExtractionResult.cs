using CareerIntelligence.Domain;

namespace CareerIntelligence.Application.Opportunities;

public sealed record JobPostingExtractionResult(
    ExtractedField<string> CompanyName,
    ExtractedField<string> Title,
    ExtractedField<string> Location,
    ExtractedField<WorkArrangement> WorkArrangementField,
    ExtractedField<string> RemotePolicyText,
    ExtractedCompensation Compensation,
    ExtractedField<string> Responsibilities,
    ExtractedField<string> RequiredQualifications,
    ExtractedField<string> PreferredQualifications)
{
    public ExtractedField<WorkArrangement> WorkArrangement => WorkArrangementField;

    public static JobPostingExtractionResult Empty { get; } = new(
        new ExtractedField<string>(null, ExtractionConfidence.None, ExtractionSource.None, null),
        new ExtractedField<string>(null, ExtractionConfidence.None, ExtractionSource.None, null),
        new ExtractedField<string>(null, ExtractionConfidence.None, ExtractionSource.None, null),
        new ExtractedField<WorkArrangement>(CareerIntelligence.Domain.WorkArrangement.Unknown, ExtractionConfidence.None, ExtractionSource.None, null),
        new ExtractedField<string>(null, ExtractionConfidence.None, ExtractionSource.None, null),
        new ExtractedCompensation(null, null, null, null, ExtractionConfidence.None, ExtractionSource.None, null),
        new ExtractedField<string>(null, ExtractionConfidence.None, ExtractionSource.None, null),
        new ExtractedField<string>(null, ExtractionConfidence.None, ExtractionSource.None, null),
        new ExtractedField<string>(null, ExtractionConfidence.None, ExtractionSource.None, null));
}
