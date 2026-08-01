namespace CareerIntelligence.Application.Opportunities;

public sealed record JobPostingExtractionRequest(
    string RawPostingText,
    IReadOnlySet<JobPostingField>? RequestedFields = null);
