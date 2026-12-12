using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MixxFit.Api.Domain.Entities.Coaches;

namespace MixxFit.Api.Infrastructure.Persistence.Configurations;

public class CoachConfiguration : IEntityTypeConfiguration<Coach>
{
    public void Configure(EntityTypeBuilder<Coach> builder)
    {
        builder.ToTable("Coaches");

        builder.HasKey(x => x.UserId);

        builder.HasOne(x => x.User)
            .WithOne(u => u.Coach)
            .HasForeignKey<Coach>(x => x.UserId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
