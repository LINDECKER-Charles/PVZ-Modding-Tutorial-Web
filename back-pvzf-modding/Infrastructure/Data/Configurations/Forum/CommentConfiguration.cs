using BoilerplateJWT.Domain.Entities.Forum;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BoilerplateJWT.Infrastructure.Data.Configurations.Forum
{
    public class CommentConfiguration : IEntityTypeConfiguration<Comment>
    {
        public void Configure(EntityTypeBuilder<Comment> builder)
        {
            // Topic (cascade), auteur (restrict pour éviter cycles), self-ref.
            builder.HasOne(c => c.Topic).WithMany(t => t.Comments)
                .HasForeignKey(c => c.TopicId)
                .OnDelete(DeleteBehavior.Cascade);
            builder.HasOne(c => c.Author).WithMany()
                .HasForeignKey(c => c.AuthorId)
                .OnDelete(DeleteBehavior.Restrict);  // on soft-delete le compte ? sinon gérer en amont
            builder.HasOne(c => c.ParentComment).WithMany(c => c.Replies)
                .HasForeignKey(c => c.ParentCommentId)
                .OnDelete(DeleteBehavior.Restrict);
            // Masquage modération : SetNull si le modérateur part (audit informatif).
            builder.HasOne(c => c.HiddenByUser).WithMany()
                .HasForeignKey(c => c.HiddenByUserId)
                .OnDelete(DeleteBehavior.SetNull);

            builder.HasIndex(c => new { c.TopicId, c.CreatedAt });
        }
    }
}
