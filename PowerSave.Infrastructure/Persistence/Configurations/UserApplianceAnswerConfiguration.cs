using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PowerSave.Domain.Entities;

namespace PowerSave.Infrastructure.Persistence.Configurations;

public class UserApplianceAnswerConfiguration : IEntityTypeConfiguration<UserApplianceAnswer>
{
    public void Configure(EntityTypeBuilder<UserApplianceAnswer> builder)
    {
        builder.ToTable("UserApplianceAnswers");

        builder.HasKey(a => a.Id);

        builder.Property(a => a.DeviceCode)
            .HasMaxLength(32)
            .IsRequired();

        builder.Property(a => a.QuestionKey)
            .HasMaxLength(32)
            .IsRequired();

        builder.Property(a => a.AnswerValue)
            .HasMaxLength(200)
            .IsRequired();

        builder.HasIndex(a => new { a.UserApplianceId, a.QuestionKey })
            .IsUnique();

        builder.HasOne(a => a.UserAppliance)
            .WithMany()
            .HasForeignKey(a => a.UserApplianceId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
