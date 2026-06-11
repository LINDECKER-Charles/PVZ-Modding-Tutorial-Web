using BoilerplateJWT.Domain.Entities.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BoilerplateJWT.Infrastructure.Data.Configurations.Messaging
{
    public class ConversationConfiguration : IEntityTypeConfiguration<Conversation>
    {
        public void Configure(EntityTypeBuilder<Conversation> builder)
        {
            // Paire ordonnée (A = min(id), B = max(id)) : un index unique garantit
            // une seule conversation par couple d'utilisateurs (cf. Conversation).
            builder.HasIndex(c => new { c.ParticipantAId, c.ParticipantBId }).IsUnique();

            builder.HasOne(c => c.ParticipantA).WithMany()
                .HasForeignKey(c => c.ParticipantAId)
                .OnDelete(DeleteBehavior.Restrict);
            builder.HasOne(c => c.ParticipantB).WithMany()
                .HasForeignKey(c => c.ParticipantBId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.ToTable(t => t.HasCheckConstraint(
                "CK_Conversation_OrderedDistinctPair",
                "\"ParticipantAId\" < \"ParticipantBId\""));
        }
    }
}
