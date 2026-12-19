using MixxFit.Api.Domain.Entities.ValueObjects.Weights;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MixxFit.Api.Domain.Entities.WeightEntries;

namespace MixxFit.Api.Infrastructure.Persistence.Configurations;

public class WeightEntryConfiguration : IEntityTypeConfiguration<WeightEntry>
{
    public void Configure(EntityTypeBuilder<WeightEntry> builder)
    {
        builder.ToTable(t =>
        {
            t.HasCheckConstraint($"CK_{nameof(WeightEntry)}_NonNegative{nameof(WeightEntry.Weight)}", $"\"{nameof(WeightEntry.Weight)}\" >= 0");
        });
        
        builder.HasKey(we => we.Id);

        builder.HasOne(we => we.FitnessProfile)
            .WithMany()
            .HasForeignKey(we => we.FitnessProfileId)
            .OnDelete(DeleteBehavior.Cascade);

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
    }
}