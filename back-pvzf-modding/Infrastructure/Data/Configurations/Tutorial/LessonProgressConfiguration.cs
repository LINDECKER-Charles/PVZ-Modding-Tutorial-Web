using BoilerplateJWT.Domain.Entities.Tutorial;
using BoilerplateJWT.Infrastructure.Data.Converters;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BoilerplateJWT.Infrastructure.Data.Configurations.Tutorial
{
    public class LessonProgressConfiguration : IEntityTypeConfiguration<LessonProgress>
    {
        public void Configure(EntityTypeBuilder<LessonProgress> builder)
        {
            // Progression par utilisateur.
            builder.Property(p => p.State)
                .HasConversion(new SnakeCaseLowerEnumConverter<LessonProgressState>()).HasMaxLength(20);

            builder.HasOne(p => p.User).WithMany()
                .HasForeignKey(p => p.UserId)
                .OnDelete(DeleteBehavior.Cascade);
            builder.HasOne(p => p.Lesson).WithMany()
                .HasForeignKey(p => p.LessonId)
                .OnDelete(DeleteBehavior.Cascade);

            // Une seule ligne de progression par couple user/lesson (cible de l'upsert).
            builder.HasIndex(p => new { p.UserId, p.LessonId })
                .IsUnique();
        }
    }
}
