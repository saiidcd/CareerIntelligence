namespace CareerIntelligence.Domain;

public sealed class ProfileKeyword
{
    private ProfileKeyword()
    {
    }

    public ProfileKeyword(Guid id, Guid careerProfileId, string phrase, KeywordCategory category, int weight) : this()
    {
        Id = id == Guid.Empty ? Guid.NewGuid() : id;
        CareerProfileId = careerProfileId == Guid.Empty ? throw new DomainValidationException("CareerProfileId is required.") : careerProfileId;
        Phrase = Guard.Required(phrase, nameof(Phrase), 2, 120);
        Category = category;
        Weight = weight;
    }

    public Guid Id { get; private set; }
    public Guid CareerProfileId { get; private set; }
    public string Phrase { get; private set; } = string.Empty;
    public KeywordCategory Category { get; private set; }
    public int Weight { get; private set; }
}
