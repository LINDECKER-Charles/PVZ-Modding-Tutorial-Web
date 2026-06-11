using BoilerplateJWT.Domain.Entities.Tutorial;
using BoilerplateJWT.Infrastructure.Data.Converters;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BoilerplateJWT.Infrastructure.Data.Configurations.Tutorial
{
    public class ModuleConfiguration : IEntityTypeConfiguration<Module>
    {
        public void Configure(EntityTypeBuilder<Module> builder)
        {
            builder.HasIndex(m => m.Slug).IsUnique();

            builder.Property(m => m.Status)
                .HasConversion(new SnakeCaseLowerEnumConverter<ContentStatus>()).HasMaxLength(20);

            // Auteur (restrict = on ne perd pas le cursus si l'auteur part).
            builder.HasOne(m => m.Author).WithMany()
                .HasForeignKey(m => m.AuthorId)
                .OnDelete(DeleteBehavior.Restrict);

            // Index de listing (cursus par langue ordonné/publié).
            builder.HasIndex(m => new { m.Language, m.Status, m.Order });
        }
    }
}
