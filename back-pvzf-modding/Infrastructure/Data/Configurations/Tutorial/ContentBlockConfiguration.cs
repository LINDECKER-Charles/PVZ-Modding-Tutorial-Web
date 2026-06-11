using BoilerplateJWT.Domain.Entities.Tutorial;
using BoilerplateJWT.Infrastructure.Data.Converters;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BoilerplateJWT.Infrastructure.Data.Configurations.Tutorial
{
    public class ContentBlockConfiguration : IEntityTypeConfiguration<ContentBlock>
    {
        public void Configure(EntityTypeBuilder<ContentBlock> builder)
        {
            // Blocs ordonnés d'un mini-cours.
            builder.Property(b => b.Type)
                .HasConversion(new SnakeCaseLowerEnumConverter<ContentBlockType>()).HasMaxLength(20);
            builder.Property(b => b.VideoProvider)
                .HasConversion(new SnakeCaseLowerEnumConverter<VideoProvider>()).HasMaxLength(20);

            builder.Property(b => b.Language).HasMaxLength(30);
            builder.Property(b => b.FileName).HasMaxLength(200);
            builder.Property(b => b.VideoUrl).HasMaxLength(500);
            builder.Property(b => b.VideoId).HasMaxLength(64);
            builder.Property(b => b.VideoTitle).HasMaxLength(200);
            builder.Property(b => b.CalloutVariant).HasMaxLength(40);
            builder.Property(b => b.Heading).HasMaxLength(200);

            // Blocs média (image / gallery / compare).
            builder.Property(b => b.CompareBeforeUrl).HasMaxLength(500);
            builder.Property(b => b.CompareAfterUrl).HasMaxLength(500);
            builder.Property(b => b.CompareBeforeLabel).HasMaxLength(120);
            builder.Property(b => b.CompareAfterLabel).HasMaxLength(120);
            builder.Property(b => b.CompareBeforeAlt).HasMaxLength(300);
            builder.Property(b => b.CompareAfterAlt).HasMaxLength(300);

            builder.HasOne(b => b.Lesson).WithMany(l => l.ContentBlocks)
                .HasForeignKey(b => b.LessonId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.HasIndex(b => new { b.LessonId, b.Order });
        }
    }
}
