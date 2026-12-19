using MixxFit.Api.Domain.Entities.ValueObjects.Weights;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MixxFit.Api.Domain.Entities.WeightGoals;
using MixxFit.Api.Infrastructure.Persistence.Constants;

namespace MixxFit.Api.Infrastructure.Persistence.Configurations;

public class WeightGoalConfiguration : IEntityTypeConfiguration<WeightGoal>
{
    public void Configure(EntityTypeBuilder<WeightGoal> builder)
    {
        builder.ToTable(t =>
        {
            t.HasCheckConstraint(WeightGoalDbConstants.ConstraintTargetWeightPerGoalType,
                FormattableString.Invariant($"""
                    ("GoalType" = '{nameof(GoalType.Lose)}' AND "TargetWeight" < "StartingWeight")
                    OR ("GoalType" = '{nameof(GoalType.Gain)}' AND "TargetWeight" > "StartingWeight")
                    OR ("GoalType" = '{nameof(GoalType.Maintain)}'
                        AND ABS("TargetWeight" - "StartingWeight") <= "StartingWeight" * {WeightGoalConstants.MaintainToleranceRatio})
                    """));
        });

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
                .HasPrecision(WeightConstants.Precision, WeightConstants.Scale)
                .IsRequired());
        
        builder.ComplexProperty(wg => wg.StartingWeight,
            weight => weight.Property(w => w.Value)
                .HasColumnName(nameof(WeightGoal.StartingWeight))
                .HasPrecision(WeightConstants.Precision, WeightConstants.Scale)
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

        builder.Property(wg => wg.DeactivatedAt)
            .IsRequired(false);

        builder.HasIndex(wg => wg.FitnessProfileId, WeightGoalDbConstants.IndexOneActivePerProfile)
            .IsUnique()
            .HasFilter("\"GoalStatus\" = 'InProgress' AND \"IsDeleted\" = FALSE");
        
        builder.HasIndex(wg => wg.GoalStatus);
        builder.HasIndex(wg => wg.GoalSetAt);
        builder.HasIndex(wg => wg.GoalType);

        builder.Property(wg => wg.Version)
            .IsRowVersion();

    }
}
