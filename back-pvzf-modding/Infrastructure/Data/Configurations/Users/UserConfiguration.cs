using BoilerplateJWT.Domain.Entities.AuthTokens;
using BoilerplateJWT.Domain.Entities.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BoilerplateJWT.Infrastructure.Data.Configurations.Users
{
    public class UserConfiguration : IEntityTypeConfiguration<User>
    {
        public void Configure(EntityTypeBuilder<User> builder)
        {
            builder.HasIndex(u => u.Slug)
                .IsUnique();

            builder.HasIndex(u => u.Email)
                .IsUnique();

            builder.HasOne(u => u.VerificationToken)
                .WithOne(t => t.User)
                .HasForeignKey<VerificationToken>(t => t.UserId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.HasOne(u => u.ResetToken)
                .WithOne(t => t.User)
                .HasForeignKey<ResetToken>(t => t.UserId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.HasOne(u => u.RefreshToken)
                .WithOne(t => t.User)
                .HasForeignKey<RefreshToken>(t => t.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        }
    }
}
