using CareerIntelligence.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CareerIntelligence.Infrastructure.Persistence.Configurations;

public sealed class JobApplicationConfiguration : IEntityTypeConfiguration<JobApplication>
{
    public void Configure(EntityTypeBuilder<JobApplication> builder)
    {
        builder.ToTable("JobApplications");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.CurrentStage).HasConversion<string>().HasMaxLength(64);
        builder.Property(x => x.WaitingOn).HasConversion<string>().HasMaxLength(32);
        builder.Property(x => x.CurrentContactName).HasMaxLength(200);
        builder.Property(x => x.CurrentContactEmail).HasMaxLength(320);
        builder.Property(x => x.ResumeVersion).HasMaxLength(100);
        builder.Property(x => x.CoverLetterVersion).HasMaxLength(100);
        builder.Property(x => x.ApplicationUrl).HasMaxLength(1000);
        builder.Property(x => x.Notes).HasMaxLength(8000);

        builder.HasIndex(x => x.OpportunityId).IsUnique();
        builder.HasOne<Opportunity>()
            .WithOne()
            .HasForeignKey<JobApplication>(x => x.OpportunityId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Navigation(x => x.Activities).AutoInclude();
    }
}
