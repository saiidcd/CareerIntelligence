using CareerIntelligence.Domain;

namespace CareerIntelligence.Application.Opportunities;

public sealed record JobPageMetadataHints(
    ExtractedField<string>? CompanyName,
    ExtractedField<string>? Title,
    ExtractedField<string>? Location,
    ExtractedField<WorkArrangement>? WorkArrangement,
    ExtractedField<EmploymentType>? EmploymentType);
