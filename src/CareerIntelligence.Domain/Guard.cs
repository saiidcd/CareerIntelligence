namespace CareerIntelligence.Domain;

internal static class Guard
{
    public static string Required(string? value, string name, int minLength, int maxLength)
    {
        var trimmed = value?.Trim();
        if (string.IsNullOrWhiteSpace(trimmed))
        {
            throw new DomainValidationException($"{name} is required.");
        }

        if (trimmed.Length < minLength || trimmed.Length > maxLength)
        {
            throw new DomainValidationException($"{name} must be between {minLength} and {maxLength} characters.");
        }

        return trimmed;
    }
}
