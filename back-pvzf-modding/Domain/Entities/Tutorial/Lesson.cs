using System.ComponentModel.DataAnnotations;
using BoilerplateJWT.Domain.Entities.Users;

namespace BoilerplateJWT.Domain.Entities.Tutorial
{
    /// <summary>
    /// Mini-cours : l'unité pédagogique (un article Markdown ordonné dans un module).
    /// Hérite de la langue de son <see cref="Module"/>. Voir docs/tutorial-system.md §3.4.
    /// </summary>
    public class Lesson
    {
        [Key]
        public int Id { get; set; }

        public int ModuleId { get; set; }
        public Module Module { get; set; } = null!;

        [Required, MaxLength(90)]
        public required string Slug { get; set; }   // unique

        [Required, MaxLength(160)]
        public required string Title { get; set; }

        [MaxLength(300)]
        public string? Summary { get; set; }

        // Corps en Markdown brut. Pas de MaxLength EF -> colonne text. Limite applicative (cf. §8).
        [Required]
        public required string BodyMarkdown { get; set; }

        [Required]
        public int Order { get; set; } = 0;   // ordre dans le module

        [Required]
        public ContentStatus Status { get; set; } = ContentStatus.Draft;

        // Durée de lecture estimée (min), calculée à l'enregistrement.
        public int? ReadingMinutes { get; set; }

        public int AuthorId { get; set; }
        public User Author { get; set; } = null!;

        [Required]
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public DateTime? UpdatedAt { get; set; }
    }
}
