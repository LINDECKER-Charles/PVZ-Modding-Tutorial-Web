using BoilerplateJWT.Domain.Entities.Forum;
using BoilerplateJWT.Infrastructure.Data.Converters;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BoilerplateJWT.Infrastructure.Data.Configurations.Forum
{
    public class TopicConfiguration : IEntityTypeConfiguration<Topic>
    {
        public void Configure(EntityTypeBuilder<Topic> builder)
        {
            builder.HasIndex(t => t.Slug).IsUnique();

            builder.Property(t => t.Type)
                .HasConversion(new SnakeCaseLowerEnumConverter<TopicType>()).HasMaxLength(20);
            builder.Property(t => t.Status)
                .HasConversion(new SnakeCaseLowerEnumConverter<TopicStatus>()).HasMaxLength(20);

            builder.HasOne(t => t.Author).WithMany()
                .HasForeignKey(t => t.AuthorId)
                .OnDelete(DeleteBehavior.Cascade);   // suppression du compte -> ses topics partent
            builder.HasOne(t => t.Category).WithMany()
                .HasForeignKey(t => t.CategoryId)
                .OnDelete(DeleteBehavior.SetNull);

            // Masquage modération : on conserve l'audit du masquage si le modérateur part
            // (SetNull plutôt que cascade, l'auteur du masquage est purement informatif).
            builder.HasOne(t => t.HiddenByUser).WithMany()
                .HasForeignKey(t => t.HiddenByUserId)
                .OnDelete(DeleteBehavior.SetNull);

            // Index de listing fréquents. Language en tête : le filtrage par langue est
            // appliqué par défaut sur la liste des topics (cf. spec i18n §4.2).
            builder.HasIndex(t => new { t.Language, t.Status, t.Type, t.CreatedAt });
            // Tri par activité récente (« Recent » / fenêtre de candidats « Hot »).
            builder.HasIndex(t => new { t.Status, t.LastActivityAt })
                .IsDescending(false, true);
            // Tri « Top » (par score décroissant) sur les topics publiés visibles.
            builder.HasIndex(t => new { t.Status, t.Score })
                .IsDescending(false, true);

            // Groupes de traduction (forum uniquement : les topics restent traduisibles).
            builder.HasIndex(t => t.TranslationGroupId);
        }
    }
}
