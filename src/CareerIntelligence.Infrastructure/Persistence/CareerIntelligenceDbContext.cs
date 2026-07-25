using CareerIntelligence.Domain;
using Microsoft.EntityFrameworkCore;

namespace CareerIntelligence.Infrastructure.Persistence;

public sealed class CareerIntelligenceDbContext(DbContextOptions<CareerIntelligenceDbContext> options) : DbContext(options)
{
    public DbSet<Opportunity> Opportunities => Set<Opportunity>();
    public DbSet<CareerProfile> CareerProfiles => Set<CareerProfile>();
    public DbSet<ProfileKeyword> ProfileKeywords => Set<ProfileKeyword>();
    public DbSet<JobEvaluation> JobEvaluations => Set<JobEvaluation>();
    public DbSet<EvaluationFinding> EvaluationFindings => Set<EvaluationFinding>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(CareerIntelligenceDbContext).Assembly);
    }
}
