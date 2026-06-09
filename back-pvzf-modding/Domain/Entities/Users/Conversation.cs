using System.ComponentModel.DataAnnotations;

namespace BoilerplateJWT.Domain.Entities.Users
{
    /// <summary>
    /// Conversation privée 1-à-1. La paire de participants est stockée ORDONNÉE
    /// (<see cref="ParticipantAId"/> = min(id), <see cref="ParticipantBId"/> = max(id))
    /// afin de garantir l'unicité via un index composite : une seule conversation
    /// possible par couple d'utilisateurs, indépendamment de qui l'a initiée.
    /// </summary>
    public class Conversation
    {
        public int Id { get; set; }

        public int ParticipantAId { get; set; }
        public User ParticipantA { get; set; } = null!;

        public int ParticipantBId { get; set; }
        public User ParticipantB { get; set; } = null!;

        [Required]
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        /// <summary>Dernière activité (dernier message). Pilote le tri de la liste des conversations.</summary>
        [Required]
        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

        public ICollection<Message> Messages { get; set; } = new List<Message>();
    }
}
