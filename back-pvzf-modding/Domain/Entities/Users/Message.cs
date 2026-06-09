using System.ComponentModel.DataAnnotations;

namespace BoilerplateJWT.Domain.Entities.Users
{
    /// <summary>
    /// Nature d'un <see cref="Message"/> : texte brut ou image (photo jointe).
    /// Stocké en snake_case (cf. converter du DbContext, comme les autres enums).
    /// </summary>
    public enum MessageType
    {
        Text = 0,
        Image = 1
    }

    /// <summary>
    /// Message d'une conversation privée. <see cref="ReadAt"/> nullable : non lu tant
    /// que null (porté par le destinataire, c.-à-d. l'autre participant que l'expéditeur).
    /// <para>
    /// Un message <see cref="MessageType.Image"/> porte <see cref="ImageUrl"/> (WebP pleine
    /// taille, chemin RELATIF non servi statiquement — accès gaté par endpoint) et
    /// <see cref="Srcset"/> (variantes responsive). Son <see cref="Body"/> est vide.
    /// </para>
    /// </summary>
    public class Message
    {
        public int Id { get; set; }

        public int ConversationId { get; set; }
        public Conversation Conversation { get; set; } = null!;

        public int SenderId { get; set; }
        public User Sender { get; set; } = null!;

        /// <summary>Type de message : texte (défaut) ou image.</summary>
        public MessageType Type { get; set; } = MessageType.Text;

        /// <summary>
        /// Corps texte. Toujours non-null : chaîne vide pour un message image.
        /// </summary>
        [Required, MaxLength(MaxBodyLength)]
        public required string Body { get; set; }

        /// <summary>
        /// Chemin relatif du WebP pleine taille (ex. <c>uploads/messages/{conversationId}/&lt;guid&gt;.webp</c>),
        /// non servi en statique : l'accès est gaté par <c>GET /api/messages/media/...</c>. Null hors image.
        /// </summary>
        [MaxLength(MaxImageUrlLength)]
        public string? ImageUrl { get; set; }

        /// <summary>Valeur prête à l'emploi pour l'attribut <c>srcset</c> (variantes WebP). Null hors image.</summary>
        [MaxLength(MaxSrcsetLength)]
        public string? Srcset { get; set; }

        [Required]
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public DateTime? ReadAt { get; set; }

        public const int MaxBodyLength = 4000;
        public const int MaxImageUrlLength = 512;
        public const int MaxSrcsetLength = 4000;
    }
}
