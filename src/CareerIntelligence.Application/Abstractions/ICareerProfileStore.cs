using CareerIntelligence.Domain;

namespace CareerIntelligence.Application.Abstractions;

public interface ICareerProfileStore
{
    Task<CareerProfile> GetActiveAsync(CancellationToken cancellationToken);
}
