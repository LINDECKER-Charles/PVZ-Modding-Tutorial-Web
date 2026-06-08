using System.ComponentModel.DataAnnotations;
using BoilerplateJWT.Domain.Entities.Users;

namespace BoilerplateJWT.Domain.Entities.Tutorial
{
    /// <summary>
    /// Snapshot immuable de l'état d'un <see cref="Lesson"/> avant une mise à jour.
    /// Capturé par <c>LessonService.Update</c> juste avant d'appliquer le nouvel état,
    /// pour permettre l'historique et la restauration. Les blocs sont sérialisés en JSON
    /// (liste ordonnée), découplant le snapshot de la table <see cref="ContentBlock"/> vivante.
    /// </summary>
    public class LessonVersion
    {
        [Key]
        public int Id { get; set; }

        public int LessonId { get; set; }
        public Lesson Lesson { get; set; } = null!;

        /// <summary>Numéro de version croissant (1..n) par mini-cours.</summary>
        [Required]
        public int VersionNumber { get; set; }

        [Required, MaxLength(160)]
        public required string Title { get; set; }

        [MaxLength(300)]
        public string? Summary { get; set; }

        public int? Difficulty { get; set; }

        /// <summary>Liste ordonnée de blocs sérialisée en JSON au moment du snapshot.</summary>
        [Required]
        public required string BlocksJson { get; set; }

        public int EditorId { get; set; }
        public User Editor { get; set; } = null!;

        [Required]
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}
