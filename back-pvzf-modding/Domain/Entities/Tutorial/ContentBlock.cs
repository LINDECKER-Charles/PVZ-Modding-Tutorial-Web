using System.ComponentModel.DataAnnotations;

namespace BoilerplateJWT.Domain.Entities.Tutorial
{
    /// <summary>
    /// Bloc de contenu ordonné d'un <see cref="Lesson"/> (markdown, code ou vidéo).
    /// Remplace le champ déprécié <see cref="Lesson.BodyMarkdown"/> : un mini-cours
    /// est désormais une liste ordonnée de blocs. Les colonnes spécifiques à un type
    /// sont nullables et seules celles correspondant au <see cref="Type"/> sont renseignées.
    /// </summary>
    public class ContentBlock
    {
        [Key]
        public int Id { get; set; }

        public int LessonId { get; set; }
        public Lesson Lesson { get; set; } = null!;

        /// <summary>Position 0..n-1 dans le mini-cours (normalisée à l'enregistrement).</summary>
        [Required]
        public int Order { get; set; }

        [Required]
        public ContentBlockType Type { get; set; }

        // --- type = markdown (réutilisé comme corps des blocs callout) ---
        public string? Markdown { get; set; }

        // --- type = callout ---
        /// <summary>Variante visuelle du callout (objectives, tip, warning, …).</summary>
        [MaxLength(40)]
        public string? CalloutVariant { get; set; }

        /// <summary>Titre optionnel du callout (override de l'intitulé par défaut de la variante).</summary>
        [MaxLength(200)]
        public string? Heading { get; set; }

        // --- type = code ---
        public string? Code { get; set; }

        [MaxLength(30)]
        public string? Language { get; set; }

        [MaxLength(200)]
        public string? FileName { get; set; }

        // --- type = video ---
        public VideoProvider? VideoProvider { get; set; }

        /// <summary>URL d'origine canonicalisée soumise par l'auteur.</summary>
        [MaxLength(500)]
        public string? VideoUrl { get; set; }

        /// <summary>Identifiant extrait (le front construit l'iframe à partir du provider + id).</summary>
        [MaxLength(64)]
        public string? VideoId { get; set; }

        /// <summary>Titre accessible obligatoire (a11y) pour le lecteur embarqué.</summary>
        [MaxLength(200)]
        public string? VideoTitle { get; set; }

        // --- type = image / gallery ---
        /// <summary>
        /// Médias sérialisés en JSON (tableau d'objets <c>{ url, caption, alt }</c>). Une seule
        /// entrée pour <c>image</c>, 1..12 pour <c>gallery</c>. URLs validées à l'écriture.
        /// </summary>
        public string? ImagesJson { get; set; }

        // --- type = compare (avant/après) ---
        [MaxLength(500)]
        public string? CompareBeforeUrl { get; set; }

        [MaxLength(500)]
        public string? CompareAfterUrl { get; set; }

        [MaxLength(120)]
        public string? CompareBeforeLabel { get; set; }

        [MaxLength(120)]
        public string? CompareAfterLabel { get; set; }

        /// <summary>Texte alternatif (a11y/SEO) de l'image « avant ». Obligatoire à la publication d'un bloc compare.</summary>
        [MaxLength(300)]
        public string? CompareBeforeAlt { get; set; }

        /// <summary>Texte alternatif (a11y/SEO) de l'image « après ». Obligatoire à la publication d'un bloc compare.</summary>
        [MaxLength(300)]
        public string? CompareAfterAlt { get; set; }
    }
}
