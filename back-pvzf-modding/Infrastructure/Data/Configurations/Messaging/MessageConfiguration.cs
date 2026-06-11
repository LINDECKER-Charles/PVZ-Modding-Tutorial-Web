using BoilerplateJWT.Domain.Entities.Users;
using BoilerplateJWT.Infrastructure.Data.Converters;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BoilerplateJWT.Infrastructure.Data.Configurations.Messaging
{
    public class MessageConfiguration : IEntityTypeConfiguration<Message>
    {
        public void Configure(EntityTypeBuilder<Message> builder)
        {
            builder.HasOne(m => m.Conversation).WithMany(c => c.Messages)
                .HasForeignKey(m => m.ConversationId)
                .OnDelete(DeleteBehavior.Cascade);

            // Type texte|image en snake_case (cohérent avec les autres enums, cf. Donation).
            builder.Property(m => m.Type)
                .HasConversion(new SnakeCaseLowerEnumConverter<MessageType>())
                .HasMaxLength(20)
                .HasDefaultValue(MessageType.Text);

            // L'expéditeur quittant la plateforme : on garde l'historique (Restrict),
            // cohérent avec Comment.Author.
            builder.HasOne(m => m.Sender).WithMany()
                .HasForeignKey(m => m.SenderId)
                .OnDelete(DeleteBehavior.Restrict);

            // Listing du fil d'une conversation, ordonné chronologiquement.
            builder.HasIndex(m => new { m.ConversationId, m.CreatedAt });
        }
    }
}
