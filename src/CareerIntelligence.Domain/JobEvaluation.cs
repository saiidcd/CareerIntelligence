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
        EvaluationTrigger trigger,
        string evaluatorVersion,
        IEnumerable<EvaluationFinding> findings,
        int? observedScore = null,
        int? potentialScore = null,
        int evidenceCompletenessPercent = 0,
        EvaluationCompletenessStatus completenessStatus = EvaluationCompletenessStatus.Unknown,
        bool isProvisional = false) : this()
    {
        Id = id == Guid.Empty ? Guid.NewGuid() : id;
        OpportunityId = opportunityId == Guid.Empty ? throw new DomainValidationException("OpportunityId is required.") : opportunityId;
        CareerProfileId = careerProfileId == Guid.Empty ? throw new DomainValidationException("CareerProfileId is required.") : careerProfileId;
        if (careerProfileVersion <= 0)
        {
            throw new DomainValidationException("CareerProfileVersion must be greater than zero.");
        }

        CareerProfileVersion = careerProfileVersion;
        if (!Enum.IsDefined(trigger))
        {
            throw new DomainValidationException("Evaluation trigger is required.");
        }

        Trigger = trigger;
        EvaluatorVersion = Guard.Required(evaluatorVersion, nameof(EvaluatorVersion), 2, 50);
        ObservedScore = Math.Clamp(observedScore ?? totalScore, 0, 100);
        TotalScore = ObservedScore;
        PotentialScore = Math.Clamp(Math.Max(potentialScore ?? ObservedScore, ObservedScore), 0, 100);
        EvidenceCompletenessPercent = Math.Clamp(evidenceCompletenessPercent, 0, 100);
        if (!Enum.IsDefined(completenessStatus))
        {
            throw new DomainValidationException("CompletenessStatus is invalid.");
        }

        CompletenessStatus = completenessStatus;
        IsProvisional = isProvisional;
        Recommendation = findings.Any(x => x.Type == FindingType.Exclusion) ? Recommendation.Skip : recommendation;
        EvaluatedAt = evaluatedAt;
        _findings.AddRange(findings);
    }

    public Guid Id { get; private set; }
    public Guid OpportunityId { get; private set; }
    public Guid CareerProfileId { get; private set; }
    public int CareerProfileVersion { get; private set; }
    public string EvaluatorVersion { get; private set; } = string.Empty;
    public EvaluationTrigger Trigger { get; private set; }
    public int TotalScore { get; private set; }
    public int ObservedScore { get; private set; }
    public int PotentialScore { get; private set; }
    public int EvidenceCompletenessPercent { get; private set; }
    public EvaluationCompletenessStatus CompletenessStatus { get; private set; }
    public bool IsProvisional { get; private set; }
    public Recommendation Recommendation { get; private set; }
    public DateTimeOffset EvaluatedAt { get; private set; }
    public IReadOnlyCollection<EvaluationFinding> Findings => _findings;
}
