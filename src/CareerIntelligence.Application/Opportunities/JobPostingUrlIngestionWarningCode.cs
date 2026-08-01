namespace CareerIntelligence.Application.Opportunities;

public enum JobPostingUrlIngestionWarningCode
{
    Redirected = 0,
    MalformedStructuredDataIgnored = 1,
    MultipleJobPostingsDetected = 2,
    StructuredDataIncomplete = 3,
    ContentMayBeIncomplete = 4,
    DynamicPageLikely = 5
}
