namespace CareerIntelligence.Domain;

public sealed class JobEvaluation
{
    private readonly List<EvaluationFinding> _findings = [];

    private JobEvaluation()
    {
    }

    public JobEvaluation(
        Guid id,
        Guid opportunityId,
        Guid careerProfileId,
        int careerProfileVersion,
        int totalScore,
        Recommendation recommendation,
        DateTimeOffset evaluatedAt,
        IEnumerable<EvaluationFinding> findings) : this()
    {
        Id = id == Guid.Empty ? Guid.NewGuid() : id;
        OpportunityId = opportunityId == Guid.Empty ? throw new DomainValidationException("OpportunityId is required.") : opportunityId;
        CareerProfileId = careerProfileId == Guid.Empty ? throw new DomainValidationException("CareerProfileId is required.") : careerProfileId;
        if (careerProfileVersion <= 0)
        {
            throw new DomainValidationException("CareerProfileVersion must be greater than zero.");
        }

        CareerProfileVersion = careerProfileVersion;
        TotalScore = Math.Clamp(totalScore, 0, 100);
        Recommendation = findings.Any(x => x.Type == FindingType.Exclusion) ? Recommendation.Skip : recommendation;
        EvaluatedAt = evaluatedAt;
        _findings.AddRange(findings);
    }

    public Guid Id { get; private set; }
    public Guid OpportunityId { get; private set; }
    public Guid CareerProfileId { get; private set; }
    public int CareerProfileVersion { get; private set; }
    public int TotalScore { get; private set; }
    public Recommendation Recommendation { get; private set; }
    public DateTimeOffset EvaluatedAt { get; private set; }
    public IReadOnlyCollection<EvaluationFinding> Findings => _findings;
}
