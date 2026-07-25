namespace CareerIntelligence.Domain;

public sealed class EvaluationFinding
{
    private EvaluationFinding()
    {
    }

    public EvaluationFinding(
        Guid id,
        Guid jobEvaluationId,
        FindingType type,
        string category,
        string explanation,
        int scoreImpact,
        string? evidence) : this()
    {
        Id = id == Guid.Empty ? Guid.NewGuid() : id;
        JobEvaluationId = jobEvaluationId == Guid.Empty ? throw new DomainValidationException("JobEvaluationId is required.") : jobEvaluationId;
        Type = type;
        Category = Guard.Required(category, nameof(Category), 2, 50);
        Explanation = Guard.Required(explanation, nameof(Explanation), 4, 400);
        ScoreImpact = scoreImpact;
        Evidence = string.IsNullOrWhiteSpace(evidence) ? null : evidence.Trim();
    }

    public Guid Id { get; private set; }
    public Guid JobEvaluationId { get; private set; }
    public FindingType Type { get; private set; }
    public string Category { get; private set; } = string.Empty;
    public string Explanation { get; private set; } = string.Empty;
    public int ScoreImpact { get; private set; }
    public string? Evidence { get; private set; }
}
