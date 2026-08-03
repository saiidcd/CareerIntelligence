using CareerIntelligence.Domain;

namespace CareerIntelligence.Application.Opportunities;

public sealed record JobPostingExtractionResult(
    ExtractedField<string> CompanyName,
    ExtractedField<string> Title,
    ExtractedField<string> Location,
    ExtractedField<WorkArrangement> WorkArrangementField,
    ExtractedField<EmploymentType> EmploymentTypeField,
    ExtractedField<string> RemotePolicyText,
    ExtractedCompensation Compensation,
    ExtractedField<string> Responsibilities,
    ExtractedField<string> RequiredQualifications,
    ExtractedField<string> PreferredQualifications)
{
    public ExtractedField<WorkArrangement> WorkArrangement => WorkArrangementField;
    public ExtractedField<EmploymentType> EmploymentType => EmploymentTypeField;

    public JobPostingExtractionResult(
        ExtractedField<string> companyName,
        ExtractedField<string> title,
        ExtractedField<string> location,
        ExtractedField<WorkArrangement> workArrangementField,
        ExtractedField<string> remotePolicyText,
        ExtractedCompensation compensation,
        ExtractedField<string> responsibilities,
        ExtractedField<string> requiredQualifications,
        ExtractedField<string> preferredQualifications)
        : this(
            companyName,
            title,
            location,
            workArrangementField,
            new ExtractedField<EmploymentType>(CareerIntelligence.Domain.EmploymentType.Unknown, ExtractionConfidence.None, ExtractionSource.None, null),
            remotePolicyText,
            compensation,
            responsibilities,
            requiredQualifications,
            preferredQualifications)
    {
    }

    public static JobPostingExtractionResult Empty { get; } = new(
        new ExtractedField<string>(null, ExtractionConfidence.None, ExtractionSource.None, null),
        new ExtractedField<string>(null, ExtractionConfidence.None, ExtractionSource.None, null),
        new ExtractedField<string>(null, ExtractionConfidence.None, ExtractionSource.None, null),
        new ExtractedField<WorkArrangement>(CareerIntelligence.Domain.WorkArrangement.Unknown, ExtractionConfidence.None, ExtractionSource.None, null),
        new ExtractedField<EmploymentType>(CareerIntelligence.Domain.EmploymentType.Unknown, ExtractionConfidence.None, ExtractionSource.None, null),
        new ExtractedField<string>(null, ExtractionConfidence.None, ExtractionSource.None, null),
        new ExtractedCompensation(
            new ExtractedField<string>(null, ExtractionConfidence.None, ExtractionSource.None, null),
            new ExtractedField<decimal>(default, ExtractionConfidence.None, ExtractionSource.None, null),
            new ExtractedField<decimal>(default, ExtractionConfidence.None, ExtractionSource.None, null),
            new ExtractedField<string>(null, ExtractionConfidence.None, ExtractionSource.None, null)),
        new ExtractedField<string>(null, ExtractionConfidence.None, ExtractionSource.None, null),
        new ExtractedField<string>(null, ExtractionConfidence.None, ExtractionSource.None, null),
        new ExtractedField<string>(null, ExtractionConfidence.None, ExtractionSource.None, null));
}
