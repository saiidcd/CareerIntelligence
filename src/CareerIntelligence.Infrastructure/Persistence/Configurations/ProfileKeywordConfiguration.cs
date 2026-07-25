using CareerIntelligence.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CareerIntelligence.Infrastructure.Persistence.Configurations;

public sealed class ProfileKeywordConfiguration : IEntityTypeConfiguration<ProfileKeyword>
{
    public void Configure(EntityTypeBuilder<ProfileKeyword> builder)
    {
        builder.ToTable("ProfileKeywords");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Phrase).HasMaxLength(120).IsRequired();
        builder.Property(x => x.Category).HasConversion<string>().HasMaxLength(32).IsRequired();
    }
}
