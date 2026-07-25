using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace CareerIntelligence.Infrastructure.Persistence;

public sealed class DatabaseInitializer(CareerIntelligenceDbContext dbContext, ILogger<DatabaseInitializer> logger)
{
    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        await dbContext.Database.MigrateAsync(cancellationToken);

        var exists = await dbContext.CareerProfiles.AnyAsync(
            x => x.Name == CareerProfileSeed.ProfileName && x.Version == CareerProfileSeed.ProfileVersion,
            cancellationToken);

        if (exists)
        {
            return;
        }

        logger.LogInformation("Seeding career profile {ProfileName} v{Version}.", CareerProfileSeed.ProfileName, CareerProfileSeed.ProfileVersion);
        await dbContext.CareerProfiles.AddAsync(CareerProfileSeed.Create(), cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
