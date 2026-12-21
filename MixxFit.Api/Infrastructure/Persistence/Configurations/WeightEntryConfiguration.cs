using MixxFit.Api.Domain.Entities.ValueObjects.Weights;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MixxFit.Api.Domain.Entities.WeightEntries;
using MixxFit.Api.Infrastructure.Persistence.Constants;

namespace MixxFit.Api.Infrastructure.Persistence.Configurations;

public class WeightEntryConfiguration : IEntityTypeConfiguration<WeightEntry>
{
    public void Configure(EntityTypeBuilder<WeightEntry> builder)
    {
        builder.ToTable(t =>
        {
            t.HasCheckConstraint(WeightEntryDbConstants.NonNegativeConstraint, $"\"{nameof(WeightEntry.Weight)}\" >= 0");
        });
        
        builder.HasKey(we => we.Id);

        builder.HasOne(we => we.FitnessProfile)
            .WithMany()
            .HasForeignKey(we => we.FitnessProfileId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(we => we.WeightGoal)
            .WithMany()
            .HasForeignKey(we => we.WeightGoalId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.SetNull);

        builder.Property(we => we.FitnessProfileId)
            .HasMaxLength(36);

        builder.ComplexProperty(w => w.Weight,
            weight => weight.Property(x => x.Value)
                .HasColumnName(nameof(WeightEntry.Weight))
                .HasPrecision(WeightConstants.Precision, WeightConstants.Scale)
                .IsRequired());
        
        builder.Property(we => we.MeasuredAt)
            .IsRequired();

        builder.Property(we => we.Version)
            .IsRowVersion();
        
        builder.Property<DateOnly>(WeightEntryDbConstants.MeasuredDate)
            .HasComputedColumnSql(
                """("MeasuredAt" AT TIME ZONE 'UTC')::date""",
                stored: true);

        
        builder.HasIndex(nameof(WeightEntry.FitnessProfileId), WeightEntryDbConstants.MeasuredDate)
            .HasDatabaseName(WeightEntryDbConstants.IndexOnePerDay)
            .IsUnique()
            .HasFilter("\"IsDeleted\" = FALSE");
            
    }
}