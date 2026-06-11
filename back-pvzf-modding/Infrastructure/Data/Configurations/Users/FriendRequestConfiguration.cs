using BoilerplateJWT.Domain.Entities.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BoilerplateJWT.Infrastructure.Data.Configurations.Users
{
    public class FriendRequestConfiguration : IEntityTypeConfiguration<FriendRequest>
    {
        public void Configure(EntityTypeBuilder<FriendRequest> builder)
        {
            builder.HasKey(fr => new { fr.RequestSenderId, fr.RequestGetterId });

            builder.HasOne(fr => fr.RequestSender)
                .WithMany(u => u.SentFriendRequests)
                .HasForeignKey(fr => fr.RequestSenderId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.HasOne(fr => fr.RequestGetter)
                .WithMany(u => u.ReceivedFriendRequests)
                .HasForeignKey(fr => fr.RequestGetterId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.Property(fr => fr.CreatedAt)
                .IsRequired();

            builder.ToTable(t => t.HasCheckConstraint(
                "CK_FriendRequest_NoSelfRequest",
                "\"RequestSenderId\" <> \"RequestGetterId\""
            ));
        }
    }
}
