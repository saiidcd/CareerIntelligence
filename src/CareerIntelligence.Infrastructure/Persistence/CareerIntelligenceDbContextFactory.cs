using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace CareerIntelligence.Infrastructure.Persistence;

public sealed class CareerIntelligenceDbContextFactory : IDesignTimeDbContextFactory<CareerIntelligenceDbContext>
{
    public CareerIntelligenceDbContext CreateDbContext(string[] args)
    {
        var optionsBuilder = new DbContextOptionsBuilder<CareerIntelligenceDbContext>();
        optionsBuilder.UseSqlite("Data Source=career-intelligence.db");
        return new CareerIntelligenceDbContext(optionsBuilder.Options);
    }
}
