using BoilerplateJWT.Domain.Entities.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BoilerplateJWT.Infrastructure.Data.Configurations.Users
{
    public class NotificationConfiguration : IEntityTypeConfiguration<Notification>
    {
        public void Configure(EntityTypeBuilder<Notification> builder)
        {
            builder.HasOne(n => n.User)
                .WithMany(u => u.Notifications)
                .HasForeignKey(n => n.UserId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.Property(n => n.MetadataJson)
                .HasMaxLength(1000);

            // Listing du centre de notifications : par utilisateur, trié récent d'abord.
            builder.HasIndex(n => new { n.UserId, n.CreatedAt })
                .IsDescending(false, true);
            // Compteur de non-lues : filtre couvrant (UserId, IsRead).
            builder.HasIndex(n => new { n.UserId, n.IsRead });
        }
    }
}
