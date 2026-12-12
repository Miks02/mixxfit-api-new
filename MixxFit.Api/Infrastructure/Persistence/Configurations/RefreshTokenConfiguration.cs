using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MixxFit.Api.Domain.Entities.RefreshTokens;

namespace MixxFit.Api.Infrastructure.Persistence.Configurations;

public class RefreshTokenConfiguration : IEntityTypeConfiguration<RefreshToken>
{
    public void Configure(EntityTypeBuilder<RefreshToken> builder)
    {
        builder.ToTable("RefreshTokens");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();

        builder.HasOne(x => x.User)
            .WithMany(u => u.RefreshTokens)
            .HasForeignKey(x => x.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Property(x => x.TokenHash)
            .IsRequired()
            .HasMaxLength(RefreshTokenConstants.TokenHashLength);

        builder.Property(x => x.ReplacedByTokenHash)
            .HasMaxLength(RefreshTokenConstants.TokenHashLength);

        builder.Property(x => x.ClientType)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(10);

        builder.Property(x => x.Platform)
            .HasConversion<string>()
            .HasMaxLength(10);

        builder.Property(x => x.UserAgent)
            .IsRequired()
            .HasMaxLength(RefreshTokenConstants.MaxUserAgentLength);

        builder.Property(x => x.CreatedByIp)
            .IsRequired()
            .HasMaxLength(RefreshTokenConstants.MaxIpLength);

        builder.Property(x => x.DeviceName)
            .HasMaxLength(RefreshTokenConstants.MaxDeviceNameLength);

        // Optimistic concurrency via Postgres xmin: two parallel rotations of the same token
        // cannot both succeed, the second SaveChanges throws DbUpdateConcurrencyException.
        builder.Property<uint>("RowVersion")
            .IsRowVersion();

        // Lookup on refresh/logout.
        builder.HasIndex(x => x.TokenHash)
            .IsUnique();

        // Active sessions listing, LogoutBySessionId, LogoutAll.
        builder.HasIndex(x => new { x.UserId, x.SessionId });

        // CleanExpiredTokensJob.
        builder.HasIndex(x => x.ExpiresAt);
    }
}
