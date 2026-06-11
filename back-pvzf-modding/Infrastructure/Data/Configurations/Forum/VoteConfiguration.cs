using BoilerplateJWT.Domain.Entities.Forum;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BoilerplateJWT.Infrastructure.Data.Configurations.Forum
{
    public class VoteConfiguration : IEntityTypeConfiguration<Vote>
    {
        public void Configure(EntityTypeBuilder<Vote> builder)
        {
            // Up/down sur topic uniquement, score dénormalisé sur Topic.
            builder.HasOne(v => v.User).WithMany()
                .HasForeignKey(v => v.UserId).OnDelete(DeleteBehavior.Cascade);
            builder.HasOne(v => v.Topic).WithMany(t => t.Votes)
                .HasForeignKey(v => v.TopicId).OnDelete(DeleteBehavior.Cascade);

            // Un seul vote par utilisateur et par topic (cible de l'upsert/toggle).
            builder.HasIndex(v => new { v.UserId, v.TopicId })
                .IsUnique();

            builder.ToTable(t => t.HasCheckConstraint(
                "CK_Vote_Value", "\"Value\" IN (-1, 1)"));
        }
    }
}
