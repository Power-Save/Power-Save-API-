using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PowerSave.Domain.Entities;

namespace PowerSave.Infrastructure.Persistence.Configurations;

public class DeviceQuestionConfiguration : IEntityTypeConfiguration<DeviceQuestion>
{
    public void Configure(EntityTypeBuilder<DeviceQuestion> builder)
    {
        builder.ToTable("DeviceQuestions");

        builder.HasKey(q => q.Id);

        builder.Property(q => q.DeviceCode)
            .HasMaxLength(32)
            .IsRequired();

        builder.Property(q => q.DeviceNameAr)
            .HasMaxLength(200)
            .IsRequired();

        builder.Property(q => q.CategoryNameAr)
            .HasMaxLength(200)
            .IsRequired();

        builder.Property(q => q.VariantsNoteAr)
            .HasMaxLength(300);

        builder.Property(q => q.QuestionKey)
            .HasMaxLength(32)
            .IsRequired();

        builder.Property(q => q.QuestionTextAr)
            .HasMaxLength(500)
            .IsRequired();

        builder.Property(q => q.QuestionTextEn)
            .HasMaxLength(500)
            .IsRequired();

        builder.Property(q => q.UnitAr)
            .HasMaxLength(64);

        builder.Property(q => q.UnitEn)
            .HasMaxLength(64);

        builder.Property(q => q.OptionsJson)
            .HasMaxLength(2000);

        builder.Property(q => q.DependsOnQuestionKey)
            .HasMaxLength(32);

        builder.Property(q => q.DependsOnValue)
            .HasMaxLength(100);

        builder.HasIndex(q => new { q.DeviceCode, q.QuestionKey })
            .IsUnique();
    }
}
