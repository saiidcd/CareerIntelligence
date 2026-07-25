using CareerIntelligence.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CareerIntelligence.Infrastructure.Persistence.Configurations;

public sealed class EvaluationFindingConfiguration : IEntityTypeConfiguration<EvaluationFinding>
{
    public void Configure(EntityTypeBuilder<EvaluationFinding> builder)
    {
        builder.ToTable("EvaluationFindings");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Type).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(x => x.Category).HasMaxLength(50).IsRequired();
        builder.Property(x => x.Explanation).HasMaxLength(400).IsRequired();
        builder.Property(x => x.Evidence).HasMaxLength(180);
    }
}
