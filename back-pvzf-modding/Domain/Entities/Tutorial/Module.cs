using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using BoilerplateJWT.Domain.Entities.Users;

namespace BoilerplateJWT.Domain.Entities.Tutorial
{
    /// <summary>
    /// Élément de premier niveau du cursus. Le cursus global = la liste ordonnée
    /// des modules publiés (pas d'entité « cursus »). Voir docs/tutorial-system.md §3.3.
    /// </summary>
    public class Module
    {
        [Key]
        public int Id { get; set; }

        [Required, MaxLength(80)]
        public required string Slug { get; set; }   // unique

        [Required, MaxLength(150)]
        public required string Title { get; set; }

        [MaxLength(500)]
        public string? Summary { get; set; }   // description courte (markdown léger)

        [Required]
        public int Order { get; set; } = 0;   // ordre dans le cursus

        [Required]
        public ContentStatus Status { get; set; } = ContentStatus.Draft;

        // i18n : langue « par défaut » du module (PP-T3). Sert de pré-remplissage à la création
        // d'un mini-cours et de langue principale d'affichage. N'est plus la source de vérité du
        // filtrage : les langues réelles du module = DISTINCT(Lessons.Language).
        [Required, MaxLength(10)]
        public required string Language { get; set; }

        // Partagé entre les versions traduites d'un même module.
        public Guid? TranslationGroupId { get; set; }

        public int AuthorId { get; set; }
        public User Author { get; set; } = null!;

        [Required]
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public DateTime? UpdatedAt { get; set; }

        [JsonIgnore]
        public ICollection<Lesson> Lessons { get; set; } = new List<Lesson>();
    }
}
