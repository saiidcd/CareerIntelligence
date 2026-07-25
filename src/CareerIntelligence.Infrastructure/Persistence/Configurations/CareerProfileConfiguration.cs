using CareerIntelligence.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CareerIntelligence.Infrastructure.Persistence.Configurations;

public sealed class CareerProfileConfiguration : IEntityTypeConfiguration<CareerProfile>
{
    public void Configure(EntityTypeBuilder<CareerProfile> builder)
    {
        builder.ToTable("CareerProfiles");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Name).HasMaxLength(200).IsRequired();
        builder.Property(x => x.SalaryCurrency).HasMaxLength(10).IsRequired();
        builder.Property(x => x.EligibleCountry).HasMaxLength(100).IsRequired();
        builder.HasIndex(x => new { x.Name, x.Version }).IsUnique();
        builder.Navigation(x => x.Keywords).UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.HasMany(x => x.Keywords).WithOne().HasForeignKey(x => x.CareerProfileId);
    }
}
