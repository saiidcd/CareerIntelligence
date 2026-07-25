namespace CareerIntelligence.Domain;

public sealed class Opportunity
{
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
        Id = id == Guid.Empty ? Guid.NewGuid() : id;
        CompanyName = Guard.Required(companyName, nameof(CompanyName), 2, 200);
        Title = Guard.Required(title, nameof(Title), 2, 250);
        RawPostingText = Guard.Required(rawPostingText, nameof(RawPostingText), 100, 200000);
        LocationText = NormalizeOptional(locationText, 250);
        SourceUrl = NormalizeOptional(sourceUrl, 1000);
        ContentHash = Guard.Required(contentHash, nameof(ContentHash), 10, 128);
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
    public JobEvaluation? JobEvaluation { get; private set; }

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

    public void AttachEvaluation(JobEvaluation evaluation, DateTimeOffset updatedAt)
    {
        ArgumentNullException.ThrowIfNull(evaluation);

        if (evaluation.OpportunityId != Id)
        {
            throw new DomainValidationException("Evaluation must belong to the opportunity.");
        }

        JobEvaluation = evaluation;
        UpdatedAt = updatedAt;
    }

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
}
