using CareerIntelligence.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CareerIntelligence.Infrastructure.Persistence.Configurations;

public sealed class ApplicationActivityConfiguration : IEntityTypeConfiguration<ApplicationActivity>
{
    public void Configure(EntityTypeBuilder<ApplicationActivity> builder)
    {
        builder.ToTable("ApplicationActivities");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Type).HasConversion<string>().HasMaxLength(64);
        builder.Property(x => x.Summary).HasMaxLength(250);
        builder.Property(x => x.Details).HasMaxLength(4000);
        builder.Property(x => x.PreviousStage).HasConversion<string>().HasMaxLength(64);
        builder.Property(x => x.NewStage).HasConversion<string>().HasMaxLength(64);

        builder.HasOne<JobApplication>()
            .WithMany(x => x.Activities)
            .HasForeignKey(x => x.JobApplicationId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(x => new { x.JobApplicationId, x.OccurredAt });
    }
}
