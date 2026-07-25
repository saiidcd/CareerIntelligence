namespace CareerIntelligence.Application.Opportunities;

public sealed record ExtractedCompensation(
    string? CompensationText,
    decimal? MinimumBaseSalary,
    decimal? MaximumBaseSalary,
    string? Currency,
    ExtractionConfidence Confidence,
    string? Evidence);
