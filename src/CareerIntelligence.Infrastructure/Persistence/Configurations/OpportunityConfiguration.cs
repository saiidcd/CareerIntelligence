using CareerIntelligence.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CareerIntelligence.Infrastructure.Persistence.Configurations;

public sealed class OpportunityConfiguration : IEntityTypeConfiguration<Opportunity>
{
    public void Configure(EntityTypeBuilder<Opportunity> builder)
    {
        builder.ToTable("Opportunities");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.CompanyName).HasMaxLength(200).IsRequired();
        builder.Property(x => x.Title).HasMaxLength(250).IsRequired();
        builder.Property(x => x.RawPostingText).HasMaxLength(200000).IsRequired();
        builder.Property(x => x.LocationText).HasMaxLength(250);
        builder.Property(x => x.SourceUrl).HasMaxLength(1000);
        builder.Property(x => x.WorkArrangement).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(x => x.EmploymentType).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(x => x.RemotePolicyText).HasMaxLength(1200);
        builder.Property(x => x.CompensationText).HasMaxLength(1200);
        builder.Property(x => x.CompensationCurrency).HasMaxLength(3);
        builder.Property(x => x.ResponsibilitiesText).HasMaxLength(12000);
        builder.Property(x => x.RequiredQualificationsText).HasMaxLength(12000);
        builder.Property(x => x.PreferredQualificationsText).HasMaxLength(12000);
        builder.Property(x => x.ContentHash).HasMaxLength(64).IsRequired();
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.HasIndex(x => x.ContentHash).IsUnique();
        builder.Navigation(x => x.Evaluations).UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.HasMany(x => x.Evaluations).WithOne().HasForeignKey(x => x.OpportunityId).OnDelete(DeleteBehavior.Cascade);
    }
}
