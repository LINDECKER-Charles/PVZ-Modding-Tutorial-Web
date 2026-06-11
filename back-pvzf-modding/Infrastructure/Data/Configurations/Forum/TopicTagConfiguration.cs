using BoilerplateJWT.Domain.Entities.Forum;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BoilerplateJWT.Infrastructure.Data.Configurations.Forum
{
    public class TopicTagConfiguration : IEntityTypeConfiguration<TopicTag>
    {
        public void Configure(EntityTypeBuilder<TopicTag> builder)
        {
            builder.HasKey(tt => new { tt.TopicId, tt.TagId });
            builder.HasOne(tt => tt.Topic).WithMany(t => t.TopicTags)
                .HasForeignKey(tt => tt.TopicId).OnDelete(DeleteBehavior.Cascade);
            builder.HasOne(tt => tt.Tag).WithMany(t => t.TopicTags)
                .HasForeignKey(tt => tt.TagId).OnDelete(DeleteBehavior.Cascade);
        }
    }
}
