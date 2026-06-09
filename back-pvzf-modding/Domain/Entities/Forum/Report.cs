using System.ComponentModel.DataAnnotations;
using BoilerplateJWT.Domain.Entities.Users;

namespace BoilerplateJWT.Domain.Entities.Forum
{
    /// <summary>
    /// Signalement polymorphe d'un contenu par un membre (sujet, commentaire ou message privé).
    /// Alimente la file de modération (cf. feature 26/34). La cible est désignée par le couple
    /// (<see cref="TargetType"/>, <see cref="TargetId"/>) — pas de FK relationnelle vers la cible,
    /// la résolution du contexte se fait à la lecture côté service.
    /// Anti-doublon : un seul signalement OUVERT par couple (reporter, type, cible) — index unique filtré.
    /// </summary>
    public class Report
    {
        [Key]
        public int Id { get; set; }

        public int ReporterUserId { get; set; }
        public User ReporterUser { get; set; } = null!;

        /// <summary>Nature de la cible signalée (topic / commentaire / message).</summary>
        [Required]
        public ReportTargetType TargetType { get; set; }

        /// <summary>Identifiant de la cible dans sa table d'origine (Topics/Comments/Messages).</summary>
        [Required]
        public int TargetId { get; set; }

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

        [MaxLength(500)]
        public string? ResolutionNote { get; set; }
    }
}
