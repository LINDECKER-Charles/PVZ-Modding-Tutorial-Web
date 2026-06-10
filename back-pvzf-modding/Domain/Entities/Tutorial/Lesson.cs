using System.ComponentModel.DataAnnotations;
using BoilerplateJWT.Domain.Entities.Users;

namespace BoilerplateJWT.Domain.Entities.Tutorial
{
    /// <summary>
    /// Mini-cours : l'unité pédagogique (un article Markdown ordonné dans un module).
    /// Porte sa propre langue (PP-T3) ; le <see cref="Module"/> agrège DISTINCT(lessons.Language).
    /// Voir docs/tutorial-system.md §3.4.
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

        // i18n : langue du mini-cours (PP-T3). Source de vérité du filtrage/agrégation par langue.
        // Défaut de pré-remplissage = Module.Language à la création (non contraignant).
        [Required, MaxLength(10)]
        public required string Language { get; set; }

        // [Déprécié] Corps Markdown legacy mono-champ. Conservé en base pour sécurité après
        // migration des données vers <see cref="ContentBlocks"/> (Lot B). Ne plus écrire/lire
        // côté API : la source de vérité est la liste ordonnée de blocs. Colonne text, limite
        // applicative (cf. §8). Maintenu non-null pour compat schéma ; rempli en interne.
        [Required]
        public required string BodyMarkdown { get; set; }

        [Required]
        public int Order { get; set; } = 0;   // ordre dans le module

        [Required]
        public ContentStatus Status { get; set; } = ContentStatus.Draft;

        // Durée de lecture estimée (min), calculée à l'enregistrement.
        public int? ReadingMinutes { get; set; }

        // Difficulté pédagogique (1 = débutant, 3 = avancé). Null = non renseignée.
        public int? Difficulty { get; set; }

        // Partagé entre les versions traduites d'un même mini-cours. Voir Module.TranslationGroupId.
        public Guid? TranslationGroupId { get; set; }

        // Topic de discussion associé (FK -> Topic, SET NULL si le topic est supprimé).
        // Créé à la demande via POST /lessons/{id}/discussion ; un seul par mini-cours.
        public int? DiscussionTopicId { get; set; }
        public Forum.Topic? DiscussionTopic { get; set; }

        public int AuthorId { get; set; }
        public User Author { get; set; } = null!;

        [Required]
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public DateTime? UpdatedAt { get; set; }

        /// <summary>Blocs de contenu ordonnés (source de vérité depuis le Lot B).</summary>
        public ICollection<ContentBlock> ContentBlocks { get; set; } = new List<ContentBlock>();

        /// <summary>Historique des versions (snapshots) du mini-cours, du plus récent au plus ancien.</summary>
        public ICollection<LessonVersion> Versions { get; set; } = new List<LessonVersion>();
    }
}
