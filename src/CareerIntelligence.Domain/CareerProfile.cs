namespace CareerIntelligence.Domain;

public sealed class CareerProfile
{
    private readonly List<ProfileKeyword> _keywords = [];

    private CareerProfile()
    {
    }

    public CareerProfile(
        Guid id,
        int version,
        string name,
        decimal minimumBaseSalary,
        string salaryCurrency,
        bool requiresRemote,
        string eligibleCountry,
        IEnumerable<ProfileKeyword>? keywords = null) : this()
    {
        Id = id == Guid.Empty ? Guid.NewGuid() : id;
        if (version <= 0)
        {
            throw new DomainValidationException("Version must be greater than zero.");
        }

        Version = version;
        Name = Guard.Required(name, nameof(Name), 2, 200);
        if (minimumBaseSalary < 0)
        {
            throw new DomainValidationException("Minimum base salary must be zero or greater.");
        }

        MinimumBaseSalary = minimumBaseSalary;
        SalaryCurrency = Guard.Required(salaryCurrency, nameof(SalaryCurrency), 3, 10).ToUpperInvariant();
        RequiresRemote = requiresRemote;
        EligibleCountry = Guard.Required(eligibleCountry, nameof(EligibleCountry), 2, 100);

        if (keywords is not null)
        {
            _keywords.AddRange(keywords);
        }
    }

    public Guid Id { get; private set; }
    public int Version { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public decimal MinimumBaseSalary { get; private set; }
    public string SalaryCurrency { get; private set; } = string.Empty;
    public bool RequiresRemote { get; private set; }
    public string EligibleCountry { get; private set; } = string.Empty;
    public IReadOnlyCollection<ProfileKeyword> Keywords => _keywords;
}
