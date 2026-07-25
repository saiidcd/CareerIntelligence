namespace CareerIntelligence.Application.Abstractions;

public interface ISystemClock
{
    DateTimeOffset UtcNow { get; }
}
