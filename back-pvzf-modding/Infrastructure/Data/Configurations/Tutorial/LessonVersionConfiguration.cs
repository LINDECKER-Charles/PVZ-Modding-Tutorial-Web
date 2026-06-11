using BoilerplateJWT.Domain.Entities.Tutorial;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BoilerplateJWT.Infrastructure.Data.Configurations.Tutorial
{
    public class LessonVersionConfiguration : IEntityTypeConfiguration<LessonVersion>
    {
        public void Configure(EntityTypeBuilder<LessonVersion> builder)
        {
            // Snapshots immuables d'un mini-cours.
            builder.HasOne(v => v.Lesson).WithMany(l => l.Versions)
                .HasForeignKey(v => v.LessonId)
                .OnDelete(DeleteBehavior.Cascade);
            builder.HasOne(v => v.Editor).WithMany()
                .HasForeignKey(v => v.EditorId)
                .OnDelete(DeleteBehavior.Restrict);
            builder.HasIndex(v => new { v.LessonId, v.VersionNumber })
                .IsUnique();
        }
    }
}
