using CareerIntelligence.Application.Abstractions;

namespace CareerIntelligence.Infrastructure;

public sealed class SystemClock : ISystemClock
{
    public DateTimeOffset UtcNow => DateTimeOffset.UtcNow;
}
