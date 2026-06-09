using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using BoilerplateJWT.Domain.Entities.Users;

namespace BoilerplateJWT.Domain.Entities.Forum
{
    public class Comment
    {
        [Key]
        public int Id { get; set; }

        public int TopicId { get; set; }
        public Topic Topic { get; set; } = null!;

        public int AuthorId { get; set; }
        public User Author { get; set; } = null!;

        // Réponse à un autre commentaire (self-ref). Null = commentaire racine.
        public int? ParentCommentId { get; set; }
        public Comment? ParentComment { get; set; }

        [JsonIgnore]
        public ICollection<Comment> Replies { get; set; } = new List<Comment>();

        [Required]
        public required string BodyMarkdown { get; set; }

        // Soft delete : on conserve la ligne pour ne pas casser les fils, on masque le contenu.
        [Required]
        public bool IsDeleted { get; set; } = false;

        // --- Masquage modération (distinct du soft-delete) ---
        // Un commentaire masqué reste affiché mais son corps n'est plus exposé aux non-staff.
        // Null = non masqué. Cf. feature 05 (rôle modérateur).
        public int? HiddenByUserId { get; set; }
        public User? HiddenByUser { get; set; }

        [MaxLength(500)]
        public string? HiddenReason { get; set; }

        public DateTime? HiddenAt { get; set; }

        [Required]
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public DateTime? UpdatedAt { get; set; }

        [JsonIgnore]
        public ICollection<Reaction> Reactions { get; set; } = new List<Reaction>();
    }
}
