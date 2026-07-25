using CareerIntelligence.Domain;

namespace CareerIntelligence.Application.Opportunities;

public sealed record JobPostingExtractionResult(
    ExtractedField<string> CompanyName,
    ExtractedField<string> Title,
    ExtractedField<string> Location,
    ExtractedField<WorkArrangement> WorkArrangement,
    ExtractedField<string> RemotePolicyText,
    ExtractedCompensation Compensation,
    ExtractedField<string> Responsibilities,
    ExtractedField<string> RequiredQualifications,
    ExtractedField<string> PreferredQualifications);
