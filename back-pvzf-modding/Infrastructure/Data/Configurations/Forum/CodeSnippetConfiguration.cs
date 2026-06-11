using BoilerplateJWT.Domain.Entities.Forum;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BoilerplateJWT.Infrastructure.Data.Configurations.Forum
{
    public class CodeSnippetConfiguration : IEntityTypeConfiguration<CodeSnippet>
    {
        public void Configure(EntityTypeBuilder<CodeSnippet> builder)
        {
            builder.HasOne(s => s.Topic).WithMany(t => t.CodeSnippets)
                .HasForeignKey(s => s.TopicId)
                .OnDelete(DeleteBehavior.Cascade);
        }
    }
}
