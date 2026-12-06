using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PowerSave.Domain.Entities;
using PowerSave.Domain.Enums;

namespace PowerSave.Infrastructure.Persistence.Configurations;

public class ApplicationUserConfiguration : IEntityTypeConfiguration<ApplicationUser>
{
    public void Configure(EntityTypeBuilder<ApplicationUser> builder)
    {
        builder.Property(u => u.PhoneNumber)
            .HasMaxLength(15)
            .IsRequired(false);

        builder.HasIndex(u => u.PhoneNumber)
            .IsUnique()
            .HasFilter("[PhoneNumber] IS NOT NULL");

        builder.Property(u => u.CreatedAtUtc)
            .IsRequired();

        builder.Property(u => u.IsActive)
            .IsRequired();

        builder.Property(u => u.Role)
            .HasDefaultValue(AccountRole.MainUser)
            .HasSentinel((AccountRole)0)
            .IsRequired();

        builder.Property(u => u.Theme)
            .HasDefaultValue(AppTheme.Light)
            .HasSentinel((AppTheme)0)
            .IsRequired();

        builder.Property(u => u.NotificationsEnabled)
            .HasDefaultValue(true)
            .IsRequired();

        builder.Property(u => u.FullName)
            .HasMaxLength(150);

        builder.Property(u => u.AvatarUrl)
            .HasMaxLength(500);

        builder.HasIndex(u => u.MainUserId);

        builder.HasOne(u => u.MainUser)
            .WithMany(u => u.FamilyMembers)
            .HasForeignKey(u => u.MainUserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(u => u.Consents)
            .WithOne(c => c.User)
            .HasForeignKey(c => c.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasMany(u => u.OtpRecords)
            .WithOne(o => o.User)
            .HasForeignKey(o => o.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(u => u.OtpRateLimit)
            .WithOne(r => r.User)
            .HasForeignKey<UserOtpRateLimit>(r => r.UserId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

