namespace CareerIntelligence.Application.Opportunities;

public enum JobPageContentWarningCode
{
    MalformedJsonLdIgnored = 0,
    MultipleJobPostingsDetected = 1,
    ContentMayBeIncomplete = 2,
    DynamicPageLikely = 3,
    StructuredCompensationCouldNotBeNormalized = 4
}
