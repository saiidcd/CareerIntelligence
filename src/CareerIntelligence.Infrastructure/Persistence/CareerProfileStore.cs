using CareerIntelligence.Application.Abstractions;
using CareerIntelligence.Domain;
using Microsoft.EntityFrameworkCore;

namespace CareerIntelligence.Infrastructure.Persistence;

public sealed class CareerProfileStore(CareerIntelligenceDbContext dbContext) : ICareerProfileStore
{
    public async Task<CareerProfile> GetActiveAsync(CancellationToken cancellationToken)
    {
        var profile = await dbContext.CareerProfiles
            .Include(x => x.Keywords)
            .OrderByDescending(x => x.Version)
            .FirstOrDefaultAsync(cancellationToken);

        return profile ?? throw new InvalidOperationException("No active career profile was found.");
    }
}
