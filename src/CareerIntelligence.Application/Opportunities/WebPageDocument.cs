namespace CareerIntelligence.Application.Opportunities;

public sealed record WebPageDocument(
    Uri FinalUrl,
    string ContentType,
    string Content,
    string? PageTitle);
