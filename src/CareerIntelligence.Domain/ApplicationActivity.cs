namespace CareerIntelligence.Domain;

public sealed class ApplicationActivity
{
    private ApplicationActivity()
    {
    }

    internal ApplicationActivity(
        Guid id,
        Guid jobApplicationId,
        DateTimeOffset occurredAt,
        ApplicationActivityType type,
        string summary,
        string? details,
        ApplicationStage? previousStage,
        ApplicationStage? newStage)
    {
        Id = id == Guid.Empty ? Guid.NewGuid() : id;
        JobApplicationId = jobApplicationId == Guid.Empty
            ? throw new DomainValidationException("JobApplicationId is required.")
            : jobApplicationId;
        OccurredAt = occurredAt;
        Type = NormalizeType(type);
        Summary = Guard.Required(summary, nameof(Summary), 2, 250);
        Details = NormalizeOptional(details, 4000);
        PreviousStage = NormalizeStage(previousStage, nameof(PreviousStage));
        NewStage = NormalizeStage(newStage, nameof(NewStage));

        if (Type == ApplicationActivityType.StageChanged)
        {
            if (NewStage is null)
            {
                throw new DomainValidationException("StageChanged activity requires NewStage.");
            }
        }
        else if (PreviousStage is not null || NewStage is not null)
        {
            throw new DomainValidationException("Only StageChanged activities may capture stage transitions.");
        }
    }

    public Guid Id { get; private set; }
    public Guid JobApplicationId { get; private set; }
    public DateTimeOffset OccurredAt { get; private set; }
    public ApplicationActivityType Type { get; private set; }
    public string Summary { get; private set; } = string.Empty;
    public string? Details { get; private set; }
    public ApplicationStage? PreviousStage { get; private set; }
    public ApplicationStage? NewStage { get; private set; }

    private static ApplicationActivityType NormalizeType(ApplicationActivityType type)
    {
        if (!Enum.IsDefined(type))
        {
            throw new DomainValidationException("Application activity type is invalid.");
        }

        return type;
    }

    private static ApplicationStage? NormalizeStage(ApplicationStage? stage, string name)
    {
        if (stage is null)
        {
            return null;
        }

        if (!Enum.IsDefined(stage.Value))
        {
            throw new DomainValidationException($"{name} is invalid.");
        }

        return stage.Value;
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
