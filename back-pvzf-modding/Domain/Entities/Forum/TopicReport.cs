using System.ComponentModel.DataAnnotations;
using BoilerplateJWT.Domain.Entities.Users;

namespace BoilerplateJWT.Domain.Entities.Forum
{
    /// <summary>
    /// Signalement d'un sujet par un membre. Alimente la file de modération (cf. feature 05/26).
    /// Anti-doublon : un seul signalement OUVERT par couple (reporter, topic) — index unique filtré.
    /// </summary>
    public class TopicReport
    {
        [Key]
        public int Id { get; set; }

        public int ReporterId { get; set; }
        public User Reporter { get; set; } = null!;

        public int TopicId { get; set; }
        public Topic Topic { get; set; } = null!;

        [Required, MaxLength(1000)]
        public required string Reason { get; set; }

        [Required]
        public ReportStatus Status { get; set; } = ReportStatus.Open;

        [Required]
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        // Résolution (modérateur) : audit informatif. Null tant que le signalement est ouvert.
        public DateTime? ResolvedAt { get; set; }

        public int? ResolvedByUserId { get; set; }
        public User? ResolvedByUser { get; set; }
    }
}
