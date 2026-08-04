using CareerIntelligence.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CareerIntelligence.Infrastructure.Persistence.Configurations;

public sealed class JobEvaluationConfiguration : IEntityTypeConfiguration<JobEvaluation>
{
    public void Configure(EntityTypeBuilder<JobEvaluation> builder)
    {
        builder.ToTable("JobEvaluations");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.EvaluatorVersion).HasMaxLength(50).IsRequired();
        builder.Property(x => x.Trigger).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(x => x.CompletenessStatus).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(x => x.Recommendation).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Navigation(x => x.Findings).UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.HasMany(x => x.Findings).WithOne().HasForeignKey(x => x.JobEvaluationId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(x => new { x.OpportunityId, x.EvaluatedAt, x.Id });
    }
}
