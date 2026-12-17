using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MixxFit.Api.Domain.Entities.WeightGoals;

namespace MixxFit.Api.Infrastructure.Persistence.Configurations;

public class WeightGoalConfiguration : IEntityTypeConfiguration<WeightGoal>
{
    public void Configure(EntityTypeBuilder<WeightGoal> builder)
    {
        builder.HasKey(wg => wg.Id);

        builder.HasOne(wg => wg.FitnessProfile)
            .WithMany()
            .HasForeignKey(wg => wg.FitnessProfileId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Property(wg => wg.FitnessProfileId)
            .HasMaxLength(36);
        
        builder.ComplexProperty(wg => wg.TargetWeight,
            weight => weight.Property(w => w.Value)
                .HasColumnName(nameof(WeightGoal.TargetWeight))
                .HasPrecision(6, 3)
                .IsRequired());
        
        builder.ComplexProperty(wg => wg.StartingWeight,
            weight => weight.Property(w => w.Value)
                .HasColumnName(nameof(WeightGoal.StartingWeight))
                .HasPrecision(6, 3)
                .IsRequired());

        builder.Property(wg => wg.GoalType)
            .HasConversion<string>()
            .IsRequired();

        builder.Property(wg => wg.GoalStatus)
            .HasConversion<string>()
            .IsRequired();

        builder.Property(wg => wg.GoalReachedAt)
            .IsRequired(false);
        
        builder.Property(wg => wg.GoalSetAt)
            .IsRequired();

    }
}