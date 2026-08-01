namespace CareerIntelligence.Application.Opportunities;

public enum JobPageContentSource
{
    None = 0,
    JsonLdJobPosting = 1,
    HtmlMainContent = 2,
    HtmlHeuristicContent = 3,
    PlainText = 4
}
