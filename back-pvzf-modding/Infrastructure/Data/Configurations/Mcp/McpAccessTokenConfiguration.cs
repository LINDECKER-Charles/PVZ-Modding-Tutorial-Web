using BoilerplateJWT.Domain.Entities.Mcp;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BoilerplateJWT.Infrastructure.Data.Configurations.Mcp
{
    public class McpAccessTokenConfiguration : IEntityTypeConfiguration<McpAccessToken>
    {
        public void Configure(EntityTypeBuilder<McpAccessToken> builder)
        {
            // L'empreinte est l'unique critère de lookup à chaque requête MCP.
            builder.HasIndex(t => t.TokenHash).IsUnique();

            // Listing admin : jetons d'un propriétaire, plus récents d'abord.
            builder.HasIndex(t => new { t.OwnerId, t.CreatedAt }).IsDescending(false, true);

            // Suppression du compte propriétaire ⇒ ses jetons disparaissent avec lui.
            builder.HasOne(t => t.Owner).WithMany()
                .HasForeignKey(t => t.OwnerId)
                .OnDelete(DeleteBehavior.Cascade);
        }
    }
}
