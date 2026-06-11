using BoilerplateJWT.Domain.Entities.AuthTokens;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BoilerplateJWT.Infrastructure.Data.Configurations.AuthTokens
{
    public class RefreshTokenConfiguration : IEntityTypeConfiguration<RefreshToken>
    {
        public void Configure(EntityTypeBuilder<RefreshToken> builder)
        {
            // Le token (hash) est l'unique critère de lookup au login/refresh : un index
            // unique évite le scan séquentiel et garantit l'absence de collision de hash.
            builder.HasIndex(rt => rt.Token)
                .IsUnique();
        }
    }
}
