using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MixxFit.Api.Domain.Entities.FitnessProfiles;

namespace MixxFit.Api.Infrastructure.Persistence.Configurations;

public class FitnessProfileConfiguration : IEntityTypeConfiguration<FitnessProfile>
{
    public void Configure(EntityTypeBuilder<FitnessProfile> builder)
    {
        builder.HasKey(fp => fp.UserId);
        
        builder.HasOne(fp => fp.User)
            .WithOne(u => u.FitnessProfile)
            .HasForeignKey<FitnessProfile>(fp => fp.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Property(fp => fp.Gender)
            .HasConversion<string>()
            .IsRequired(false);
        
        builder.Property(fp => fp.Height)
            .HasPrecision(6, 2)
            .IsRequired(false);

        builder.Property(fp => fp.DateOfBirth)
            .IsRequired(false);
    }
}