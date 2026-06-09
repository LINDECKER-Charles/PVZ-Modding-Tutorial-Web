using System.ComponentModel.DataAnnotations;

namespace BoilerplateJWT.Domain.Entities.Users
{
    /// <summary>
    /// Message d'une conversation privée. <see cref="ReadAt"/> nullable : non lu tant
    /// que null (porté par le destinataire, c.-à-d. l'autre participant que l'expéditeur).
    /// </summary>
    public class Message
    {
        public int Id { get; set; }

        public int ConversationId { get; set; }
        public Conversation Conversation { get; set; } = null!;

        public int SenderId { get; set; }
        public User Sender { get; set; } = null!;

        [Required, MaxLength(MaxBodyLength)]
        public required string Body { get; set; }

        [Required]
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public DateTime? ReadAt { get; set; }

        public const int MaxBodyLength = 4000;
    }
}
