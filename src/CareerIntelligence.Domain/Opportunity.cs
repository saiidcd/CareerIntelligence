namespace CareerIntelligence.Domain;

public sealed class Opportunity
{
    private readonly List<JobEvaluation> _evaluations = [];

    private Opportunity()
    {
    }

    public Opportunity(
        Guid id,
        OpportunityDetailsInput input,
        DateTimeOffset submittedAt) : this()
    {
        var details = ValidateDetails(input);

        Id = id == Guid.Empty ? Guid.NewGuid() : id;
        CompanyName = details.CompanyName;
        Title = details.Title;
        RawPostingText = details.RawPostingText;
        LocationText = details.LocationText;
        SourceUrl = details.SourceUrl;
        WorkArrangement = details.WorkArrangement;
        EmploymentType = details.EmploymentType;
        RemotePolicyText = details.RemotePolicyText;
        CompensationText = details.CompensationText;
        MinimumBaseSalary = details.MinimumBaseSalary;
        MaximumBaseSalary = details.MaximumBaseSalary;
        CompensationCurrency = details.CompensationCurrency;
        ResponsibilitiesText = details.ResponsibilitiesText;
        RequiredQualificationsText = details.RequiredQualificationsText;
        PreferredQualificationsText = details.PreferredQualificationsText;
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
    public WorkArrangement WorkArrangement { get; private set; }
    public EmploymentType EmploymentType { get; private set; }
    public string? RemotePolicyText { get; private set; }
    public string? CompensationText { get; private set; }
    public decimal? MinimumBaseSalary { get; private set; }
    public decimal? MaximumBaseSalary { get; private set; }
    public string? CompensationCurrency { get; private set; }
    public string? ResponsibilitiesText { get; private set; }
    public string? RequiredQualificationsText { get; private set; }
    public string? PreferredQualificationsText { get; private set; }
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

    public void UpdateDetails(OpportunityDetailsInput input, DateTimeOffset updatedAt)
    {
        var details = ValidateDetails(input);

        CompanyName = details.CompanyName;
        Title = details.Title;
        RawPostingText = details.RawPostingText;
        LocationText = details.LocationText;
        SourceUrl = details.SourceUrl;
        WorkArrangement = details.WorkArrangement;
        EmploymentType = details.EmploymentType;
        RemotePolicyText = details.RemotePolicyText;
        CompensationText = details.CompensationText;
        MinimumBaseSalary = details.MinimumBaseSalary;
        MaximumBaseSalary = details.MaximumBaseSalary;
        CompensationCurrency = details.CompensationCurrency;
        ResponsibilitiesText = details.ResponsibilitiesText;
        RequiredQualificationsText = details.RequiredQualificationsText;
        PreferredQualificationsText = details.PreferredQualificationsText;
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

    private static OpportunityDetails ValidateDetails(OpportunityDetailsInput input)
        => new OpportunityDetails(
            Guard.Required(input.CompanyName, nameof(CompanyName), 2, 200),
            Guard.Required(input.Title, nameof(Title), 2, 250),
            Guard.Required(input.RawPostingText, nameof(RawPostingText), 100, 200000),
            NormalizeOptional(input.LocationText, 250),
            NormalizeOptional(input.SourceUrl, 1000),
            NormalizeWorkArrangement(input.WorkArrangement),
            NormalizeEmploymentType(input.EmploymentType),
            NormalizeOptional(input.RemotePolicyText, 1200),
            NormalizeOptional(input.CompensationText, 1200),
            NormalizeSalary(input.MinimumBaseSalary, nameof(MinimumBaseSalary)),
            NormalizeSalary(input.MaximumBaseSalary, nameof(MaximumBaseSalary)),
            NormalizeCurrency(input.CompensationCurrency),
            NormalizeOptional(input.ResponsibilitiesText, 12000),
            NormalizeOptional(input.RequiredQualificationsText, 12000),
            NormalizeOptional(input.PreferredQualificationsText, 12000),
            Guard.Required(input.ContentHash, nameof(ContentHash), 10, 128))
        .EnsureSalaryConsistency();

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

    private static WorkArrangement NormalizeWorkArrangement(WorkArrangement workArrangement)
    {
        if (!Enum.IsDefined(workArrangement))
        {
            throw new DomainValidationException("WorkArrangement is invalid.");
        }

        return workArrangement;
    }

    private static decimal? NormalizeSalary(decimal? value, string name)
    {
        if (value is null)
        {
            return null;
        }

        if (value < 0)
        {
            throw new DomainValidationException($"{name} must be non-negative.");
        }

        return decimal.Truncate(value.Value);
    }

    private static EmploymentType NormalizeEmploymentType(EmploymentType employmentType)
    {
        if (!Enum.IsDefined(employmentType))
        {
            throw new DomainValidationException("EmploymentType is invalid.");
        }

        return employmentType;
    }

    private static string? NormalizeCurrency(string? currency)
    {
        if (string.IsNullOrWhiteSpace(currency))
        {
            return null;
        }

        var trimmed = currency.Trim().ToUpperInvariant();
        if (trimmed.Length != 3 || trimmed.Any(ch => !char.IsAsciiLetter(ch)))
        {
            throw new DomainValidationException("CompensationCurrency must be a three-letter uppercase code.");
        }

        return trimmed;
    }

    private sealed record OpportunityDetails(
        string CompanyName,
        string Title,
        string RawPostingText,
        string? LocationText,
        string? SourceUrl,
        WorkArrangement WorkArrangement,
        EmploymentType EmploymentType,
        string? RemotePolicyText,
        string? CompensationText,
        decimal? MinimumBaseSalary,
        decimal? MaximumBaseSalary,
        string? CompensationCurrency,
        string? ResponsibilitiesText,
        string? RequiredQualificationsText,
        string? PreferredQualificationsText,
        string ContentHash)
    {
        public OpportunityDetails EnsureSalaryConsistency()
        {
            if (MaximumBaseSalary is not null && MinimumBaseSalary is not null && MaximumBaseSalary < MinimumBaseSalary)
            {
                throw new DomainValidationException("MaximumBaseSalary cannot be less than MinimumBaseSalary.");
            }

            return this;
        }
    }
}
