using System.ComponentModel.DataAnnotations;

namespace BoilerplateJWT.Domain.Entities.Users
{
    public class Notification
    {
        [Key]
        public int Id { get; set; }

        [Required]
        public int UserId { get; set; }
        public User User { get; set; } = null!;

        [Required, MaxLength(50)]
        public string Type { get; set; } = null!;

        [Required, MaxLength(255)]
        public string Message { get; set; } = null!;

        [MaxLength(255)]
        public string? Link { get; set; }

        // Paramètres d'interpolation i18n sérialisés en JSON (ex {"actorName":"Bob"}).
        // La langue n'est jamais figée ici : le front traduit Type + ces params, Message
        // restant un fallback EN neutre.
        [MaxLength(1000)]
        public string? MetadataJson { get; set; }

        [Required]
        public bool IsRead { get; set; } = false;

        [Required]
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}