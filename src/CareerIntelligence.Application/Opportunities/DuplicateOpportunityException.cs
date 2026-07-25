namespace CareerIntelligence.Application.Opportunities;

public sealed class DuplicateOpportunityException : Exception
{
    public DuplicateOpportunityException() : base("An identical opportunity already exists.")
    {
    }
}
