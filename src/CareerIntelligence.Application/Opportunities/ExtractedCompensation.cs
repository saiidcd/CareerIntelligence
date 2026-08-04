namespace CareerIntelligence.Application.Opportunities;

public sealed record ExtractedCompensation(
    ExtractedField<string> CompensationText,
    ExtractedField<decimal> MinimumBaseSalary,
    ExtractedField<decimal> MaximumBaseSalary,
    ExtractedField<string> Currency)
{
    public ExtractedCompensation(
        string? compensationText,
        decimal? minimumBaseSalary,
        decimal? maximumBaseSalary,
        string? currency,
        ExtractionConfidence confidence,
        ExtractionSource source,
        string? evidence)
        : this(
            new ExtractedField<string>(compensationText, string.IsNullOrWhiteSpace(compensationText) ? ExtractionConfidence.None : confidence, string.IsNullOrWhiteSpace(compensationText) ? ExtractionSource.None : source, evidence),
            minimumBaseSalary.HasValue
                ? new ExtractedField<decimal>(minimumBaseSalary.Value, confidence, source, evidence)
                : new ExtractedField<decimal>(default, ExtractionConfidence.None, ExtractionSource.None, null),
            maximumBaseSalary.HasValue
                ? new ExtractedField<decimal>(maximumBaseSalary.Value, confidence, source, evidence)
                : new ExtractedField<decimal>(default, ExtractionConfidence.None, ExtractionSource.None, null),
            new ExtractedField<string>(currency, string.IsNullOrWhiteSpace(currency) ? ExtractionConfidence.None : confidence, string.IsNullOrWhiteSpace(currency) ? ExtractionSource.None : source, evidence))
    {
    }

    public ExtractionConfidence Confidence
        => new[]
        {
            CompensationText.Confidence,
            MinimumBaseSalary.Confidence,
            MaximumBaseSalary.Confidence,
            Currency.Confidence
        }.Max();

    public ExtractionSource Source
        => Currency.Source != ExtractionSource.None
            ? Currency.Source
            : MaximumBaseSalary.Source != ExtractionSource.None
                ? MaximumBaseSalary.Source
                : MinimumBaseSalary.Source != ExtractionSource.None
                    ? MinimumBaseSalary.Source
                    : CompensationText.Source;

    public string? Evidence
        => CompensationText.Evidence
            ?? MinimumBaseSalary.Evidence
            ?? MaximumBaseSalary.Evidence
            ?? Currency.Evidence;

    public decimal? MinimumBaseSalaryValue => MinimumBaseSalary.Confidence == ExtractionConfidence.None ? null : MinimumBaseSalary.Value;

    public decimal? MaximumBaseSalaryValue => MaximumBaseSalary.Confidence == ExtractionConfidence.None ? null : MaximumBaseSalary.Value;

    public string? CurrencyValue => Currency.Value;

    public string? CompensationTextValue => CompensationText.Value;
}
