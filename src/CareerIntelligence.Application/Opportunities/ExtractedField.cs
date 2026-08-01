namespace CareerIntelligence.Application.Opportunities;

public sealed record ExtractedField<T>(
    T? Value,
    ExtractionConfidence Confidence,
    ExtractionSource Source,
    string? Evidence);
