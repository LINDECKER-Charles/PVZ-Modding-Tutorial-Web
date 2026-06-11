using BoilerplateJWT.Domain.Entities.Tutorial;
using BoilerplateJWT.Infrastructure.Data.Converters;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BoilerplateJWT.Infrastructure.Data.Configurations.Tutorial
{
    public class LessonConfiguration : IEntityTypeConfiguration<Lesson>
    {
        public void Configure(EntityTypeBuilder<Lesson> builder)
        {
            builder.HasIndex(l => l.Slug).IsUnique();

            builder.Property(l => l.Status)
                .HasConversion(new SnakeCaseLowerEnumConverter<ContentStatus>()).HasMaxLength(20);

            // Module (cascade) + auteur (restrict).
            builder.HasOne(l => l.Module).WithMany(m => m.Lessons)
                .HasForeignKey(l => l.ModuleId)
                .OnDelete(DeleteBehavior.Cascade);
            builder.HasOne(l => l.Author).WithMany()
                .HasForeignKey(l => l.AuthorId)
                .OnDelete(DeleteBehavior.Restrict);

            // Topic de discussion associé (optionnel, SET NULL si le topic part).
            builder.HasOne(l => l.DiscussionTopic).WithMany()
                .HasForeignKey(l => l.DiscussionTopicId)
                .OnDelete(DeleteBehavior.SetNull);

            // Langue (PP-T3) : portée par le mini-cours, longueur bornée (code BCP-47).
            builder.Property(l => l.Language).HasMaxLength(10);

            // Index de listing (lessons d'un module).
            builder.HasIndex(l => new { l.ModuleId, l.Status, l.Order });
            // Listing/agrégation des leçons d'un module par langue (DISTINCT(Language), filtrage PP-T3).
            builder.HasIndex(l => new { l.ModuleId, l.Language, l.Status, l.Order });
        }
    }
}
