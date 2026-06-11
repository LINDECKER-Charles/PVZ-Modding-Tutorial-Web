using BoilerplateJWT.Domain.Entities.Forum;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BoilerplateJWT.Infrastructure.Data.Configurations.Forum
{
    public class TopicBookmarkConfiguration : IEntityTypeConfiguration<TopicBookmark>
    {
        public void Configure(EntityTypeBuilder<TopicBookmark> builder)
        {
            builder.HasOne(b => b.User).WithMany()
                .HasForeignKey(b => b.UserId).OnDelete(DeleteBehavior.Cascade);
            builder.HasOne(b => b.Topic).WithMany()
                .HasForeignKey(b => b.TopicId).OnDelete(DeleteBehavior.Cascade);
            // Un seul favori par couple (user, topic) : cible du toggle.
            builder.HasIndex(b => new { b.UserId, b.TopicId })
                .IsUnique();
        }
    }
}
