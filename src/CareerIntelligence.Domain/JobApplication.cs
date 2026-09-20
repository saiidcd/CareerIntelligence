namespace CareerIntelligence.Domain;

public sealed class JobApplication
{
    private readonly List<ApplicationActivity> _activities = [];

    private JobApplication()
    {
    }

    private JobApplication(
        Guid id,
        Guid opportunityId,
        ApplicationStage initialStage,
        DateTimeOffset createdAt,
        DateTimeOffset? appliedAt,
        string? applicationUrl,
        string? notes)
    {
        Id = id == Guid.Empty ? Guid.NewGuid() : id;
        OpportunityId = opportunityId == Guid.Empty
            ? throw new DomainValidationException("OpportunityId is required.")
            : opportunityId;
        CurrentStage = NormalizeStage(initialStage);
        AppliedAt = NormalizeAppliedAt(CurrentStage, appliedAt);
        LastActivityAt = createdAt;
        WaitingOn = WaitingOn.None;
        ApplicationUrl = NormalizeOptional(applicationUrl, 1000);
        Notes = NormalizeOptional(notes, 8000);

        AddStageChangedActivity(null, CurrentStage, createdAt);
    }

    public Guid Id { get; private set; }
    public Guid OpportunityId { get; private set; }
    public ApplicationStage CurrentStage { get; private set; }
    public DateTimeOffset? AppliedAt { get; private set; }
    public DateTimeOffset LastActivityAt { get; private set; }
    public DateTimeOffset? NextFollowUpAt { get; private set; }
    public WaitingOn WaitingOn { get; private set; }
    public string? CurrentContactName { get; private set; }
    public string? CurrentContactEmail { get; private set; }
    public string? ResumeVersion { get; private set; }
    public string? CoverLetterVersion { get; private set; }
    public string? ApplicationUrl { get; private set; }
    public string? Notes { get; private set; }
    public IReadOnlyCollection<ApplicationActivity> Activities => _activities;
    public bool IsTerminal => IsTerminalStage(CurrentStage);

    public static JobApplication Start(
        Guid id,
        Guid opportunityId,
        ApplicationStage initialStage,
        DateTimeOffset createdAt,
        DateTimeOffset? appliedAt = null,
        string? applicationUrl = null,
        string? notes = null)
        => new(id, opportunityId, initialStage, createdAt, appliedAt, applicationUrl, notes);

    public void ChangeStage(
        ApplicationStage newStage,
        DateTimeOffset occurredAt,
        DateTimeOffset? appliedAt = null,
        bool allowReopen = false,
        string? summary = null,
        string? details = null)
    {
        var normalizedStage = NormalizeStage(newStage);
        if (normalizedStage == CurrentStage)
        {
            return;
        }

        if (IsTerminalStage(CurrentStage) && !allowReopen)
        {
            throw new DomainValidationException("Terminal application stages may only change when the application is explicitly reopened.");
        }

        if (normalizedStage == ApplicationStage.Applied)
        {
            AppliedAt = NormalizeAppliedAt(normalizedStage, appliedAt ?? AppliedAt);
        }
        else if (appliedAt is not null)
        {
            AppliedAt = appliedAt;
        }

        var previousStage = CurrentStage;
        CurrentStage = normalizedStage;
        LastActivityAt = occurredAt;
        AddStageChangedActivity(previousStage, normalizedStage, occurredAt, summary, details);
    }

    public void AddActivity(
        Guid activityId,
        DateTimeOffset occurredAt,
        ApplicationActivityType type,
        string summary,
        string? details = null)
    {
        if (type == ApplicationActivityType.StageChanged)
        {
            throw new DomainValidationException("StageChanged activities are created automatically when the stage changes.");
        }

        _activities.Add(new ApplicationActivity(activityId, Id, occurredAt, type, summary, details, null, null));
        LastActivityAt = occurredAt;
    }

    public void UpdateMetadata(
        DateTimeOffset? appliedAt,
        DateTimeOffset? nextFollowUpAt,
        WaitingOn waitingOn,
        string? currentContactName,
        string? currentContactEmail,
        string? resumeVersion,
        string? coverLetterVersion,
        string? applicationUrl,
        string? notes)
    {
        WaitingOn = NormalizeWaitingOn(waitingOn);
        AppliedAt = CurrentStage == ApplicationStage.Applied
            ? NormalizeAppliedAt(CurrentStage, appliedAt ?? AppliedAt)
            : appliedAt ?? AppliedAt;
        NextFollowUpAt = nextFollowUpAt;
        CurrentContactName = NormalizeOptional(currentContactName, 200);
        CurrentContactEmail = NormalizeEmail(currentContactEmail);
        ResumeVersion = NormalizeOptional(resumeVersion, 100);
        CoverLetterVersion = NormalizeOptional(coverLetterVersion, 100);
        ApplicationUrl = NormalizeOptional(applicationUrl, 1000);
        Notes = NormalizeOptional(notes, 8000);
    }

    private void AddStageChangedActivity(
        ApplicationStage? previousStage,
        ApplicationStage newStage,
        DateTimeOffset occurredAt,
        string? summary = null,
        string? details = null)
    {
        _activities.Add(new ApplicationActivity(
            Guid.NewGuid(),
            Id,
            occurredAt,
            ApplicationActivityType.StageChanged,
            string.IsNullOrWhiteSpace(summary) ? $"Stage changed to {newStage}." : summary!,
            details,
            previousStage,
            newStage));
    }

    private static ApplicationStage NormalizeStage(ApplicationStage stage)
    {
        if (!Enum.IsDefined(stage))
        {
            throw new DomainValidationException("ApplicationStage is invalid.");
        }

        return stage;
    }

    private static WaitingOn NormalizeWaitingOn(WaitingOn waitingOn)
    {
        if (!Enum.IsDefined(waitingOn))
        {
            throw new DomainValidationException("WaitingOn is invalid.");
        }

        return waitingOn;
    }

    private static DateTimeOffset? NormalizeAppliedAt(ApplicationStage stage, DateTimeOffset? appliedAt)
    {
        if (stage == ApplicationStage.Applied && appliedAt is null)
        {
            throw new DomainValidationException("AppliedAt is required when the application stage is Applied.");
        }

        return appliedAt;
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

    private static string? NormalizeEmail(string? value)
    {
        var trimmed = NormalizeOptional(value, 320);
        if (trimmed is null)
        {
            return null;
        }

        if (!trimmed.Contains('@', StringComparison.Ordinal))
        {
            throw new DomainValidationException("CurrentContactEmail must be a valid email address.");
        }

        return trimmed;
    }

    private static bool IsTerminalStage(ApplicationStage stage)
        => stage is ApplicationStage.Accepted or ApplicationStage.Rejected or ApplicationStage.Withdrawn or ApplicationStage.Closed;
}
