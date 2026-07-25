namespace CareerIntelligence.Application.Opportunities;

public sealed class ApplicationValidationException : Exception
{
    public ApplicationValidationException(string message) : base(message)
    {
    }
}
