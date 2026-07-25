namespace CareerIntelligence.Domain;

public sealed class Opportunity
{
    private readonly List<JobEvaluation> _evaluations = [];

    private Opportunity()
    {
    }

    public Opportunity(
        Guid id,
        string companyName,
        string title,
        string rawPostingText,
        string? locationText,
        string? sourceUrl,
        string contentHash,
        DateTimeOffset submittedAt) : this()
    {
        var details = ValidateDetails(companyName, title, rawPostingText, locationText, sourceUrl, contentHash);

        Id = id == Guid.Empty ? Guid.NewGuid() : id;
        CompanyName = details.CompanyName;
        Title = details.Title;
        RawPostingText = details.RawPostingText;
        LocationText = details.LocationText;
        SourceUrl = details.SourceUrl;
        ContentHash = details.ContentHash;
        SubmittedAt = submittedAt;
        Status = OpportunityStatus.New;
    }

    public Guid Id { get; private set; }
    public string CompanyName { get; private set; } = string.Empty;
    public string Title { get; private set; } = string.Empty;
    public string RawPostingText { get; private set; } = string.Empty;
    public string? LocationText { get; private set; }
    public string? SourceUrl { get; private set; }
    public string ContentHash { get; private set; } = string.Empty;
    public OpportunityStatus Status { get; private set; }
    public DateTimeOffset SubmittedAt { get; private set; }
    public DateTimeOffset? UpdatedAt { get; private set; }
    public IReadOnlyCollection<JobEvaluation> Evaluations => _evaluations;
    public JobEvaluation? CurrentEvaluation => _evaluations
        .OrderByDescending(x => x.EvaluatedAt)
        .ThenByDescending(x => x.Id)
        .FirstOrDefault();

    public void ChangeStatus(OpportunityStatus newStatus, DateTimeOffset changedAt)
    {
        if (newStatus == Status)
        {
            return;
        }

        var allowed = Status switch
        {
            OpportunityStatus.New or OpportunityStatus.Reviewing => newStatus is OpportunityStatus.Interested or OpportunityStatus.NotInterested or OpportunityStatus.Applied or OpportunityStatus.Archived,
            OpportunityStatus.Interested => newStatus is OpportunityStatus.NotInterested or OpportunityStatus.Applied or OpportunityStatus.Archived,
            OpportunityStatus.NotInterested => newStatus is OpportunityStatus.Interested or OpportunityStatus.Archived,
            OpportunityStatus.Applied => newStatus is OpportunityStatus.Archived,
            OpportunityStatus.Archived => false,
            _ => false
        };

        if (!allowed)
        {
            throw new DomainValidationException($"Cannot change status from {Status} to {newStatus}.");
        }

        Status = newStatus;
        UpdatedAt = changedAt;
    }

    public void UpdateDetails(
        string companyName,
        string title,
        string rawPostingText,
        string? locationText,
        string? sourceUrl,
        string newContentHash,
        DateTimeOffset updatedAt)
    {
        var details = ValidateDetails(companyName, title, rawPostingText, locationText, sourceUrl, newContentHash);

        CompanyName = details.CompanyName;
        Title = details.Title;
        RawPostingText = details.RawPostingText;
        LocationText = details.LocationText;
        SourceUrl = details.SourceUrl;
        ContentHash = details.ContentHash;
        UpdatedAt = updatedAt;
    }

    public void AttachEvaluation(JobEvaluation evaluation)
    {
        ArgumentNullException.ThrowIfNull(evaluation);

        if (evaluation.OpportunityId != Id)
        {
            throw new DomainValidationException("Evaluation must belong to the opportunity.");
        }

        _evaluations.Add(evaluation);
    }

    private static OpportunityDetails ValidateDetails(
        string companyName,
        string title,
        string rawPostingText,
        string? locationText,
        string? sourceUrl,
        string contentHash)
        => new(
            Guard.Required(companyName, nameof(CompanyName), 2, 200),
            Guard.Required(title, nameof(Title), 2, 250),
            Guard.Required(rawPostingText, nameof(RawPostingText), 100, 200000),
            NormalizeOptional(locationText, 250),
            NormalizeOptional(sourceUrl, 1000),
            Guard.Required(contentHash, nameof(ContentHash), 10, 128));

    private static string? NormalizeOptional(string? value, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var trimmed = value.Trim();
        if (trimmed.Length > maxLength)
        {
            throw new DomainValidationException($"Value must be {maxLength} characters or fewer.");
        }

        return trimmed;
    }

    private sealed record OpportunityDetails(
        string CompanyName,
        string Title,
        string RawPostingText,
        string? LocationText,
        string? SourceUrl,
        string ContentHash);
}
