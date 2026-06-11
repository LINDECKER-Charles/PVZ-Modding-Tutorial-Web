using BoilerplateJWT.Domain.Entities.Forum;
using BoilerplateJWT.Infrastructure.Data.Converters;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BoilerplateJWT.Infrastructure.Data.Configurations.Forum
{
    public class ReactionConfiguration : IEntityTypeConfiguration<Reaction>
    {
        public void Configure(EntityTypeBuilder<Reaction> builder)
        {
            builder.Property(r => r.Type)
                .HasConversion(new SnakeCaseLowerEnumConverter<ReactionType>()).HasMaxLength(20);

            // Table unique polymorphe.
            builder.HasOne(r => r.User).WithMany()
                .HasForeignKey(r => r.UserId).OnDelete(DeleteBehavior.Cascade);
            builder.HasOne(r => r.Topic).WithMany(t => t.Reactions)
                .HasForeignKey(r => r.TopicId).OnDelete(DeleteBehavior.Cascade);
            builder.HasOne(r => r.Comment).WithMany(c => c.Reactions)
                .HasForeignKey(r => r.CommentId).OnDelete(DeleteBehavior.Cascade);

            builder.ToTable(t => t.HasCheckConstraint(
                "CK_Reaction_OneTarget",
                "((\"TopicId\" IS NOT NULL)::int + (\"CommentId\" IS NOT NULL)::int) = 1"));

            // Une seule réaction d'un type donné par user et par cible.
            builder.HasIndex(r => new { r.UserId, r.TopicId, r.Type })
                .IsUnique().HasFilter("\"TopicId\" IS NOT NULL");
            builder.HasIndex(r => new { r.UserId, r.CommentId, r.Type })
                .IsUnique().HasFilter("\"CommentId\" IS NOT NULL");
        }
    }
}
