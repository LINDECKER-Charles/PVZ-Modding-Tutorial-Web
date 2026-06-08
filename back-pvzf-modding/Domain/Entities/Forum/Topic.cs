using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using BoilerplateJWT.Domain.Entities.Users;

namespace BoilerplateJWT.Domain.Entities.Forum
{
    public class Topic
    {
        [Key]
        public int Id { get; set; }

        [Required, MaxLength(80)]
        public required string Slug { get; set; }   // unique

        [Required, MaxLength(200)]
        public required string Title { get; set; }

        [Required]
        public TopicType Type { get; set; } = TopicType.Question;

        [Required]
        public TopicStatus Status { get; set; } = TopicStatus.Published;

        // Langue du contenu (code BCP-47 validé via SupportedLanguages). Requise à la
        // création ; par défaut = PreferredLanguage de l'auteur. Sert au filtrage par langue.
        [Required, MaxLength(10)]
        public required string Language { get; set; }

        // Partagé entre les versions traduites d'un même topic (groupe de traduction).
        public Guid? TranslationGroupId { get; set; }

        // Corps en Markdown brut. Pas de MaxLength EF -> colonne text. Limite applicative (cf. §6).
        [Required]
        public required string BodyMarkdown { get; set; }

        [MaxLength(280)]
        public string? Excerpt { get; set; }   // résumé optionnel pour les listes

        public int AuthorId { get; set; }
        public User Author { get; set; } = null!;

        public int? CategoryId { get; set; }
        public Category? Category { get; set; }

        [Required]
        public bool IsPinned { get; set; } = false;

        [Required]
        public bool IsLocked { get; set; } = false;   // verrouillé = plus de nouveaux commentaires

        [Required]
        public int ViewCount { get; set; } = 0;

        // Score dénormalisé = somme des Value des votes. Maintenu par VoteService pour
        // un tri « Top » direct en base, sans agrégation à la lecture.
        [Required]
        public int Score { get; set; } = 0;

        // Soft delete : la ligne est conservée (fils de discussion, références), le topic
        // est masqué des lectures publiques (liste/détail/recherche). Cf. modération admin.
        [Required]
        public bool IsDeleted { get; set; } = false;

        // --- Masquage modération (distinct du soft-delete) ---
        // Un topic masqué reste listé mais son corps n'est plus exposé aux non-staff.
        // Null = non masqué. Cf. feature 05 (rôle modérateur).
        public int? HiddenByUserId { get; set; }
        public User? HiddenByUser { get; set; }

        [MaxLength(500)]
        public string? HiddenReason { get; set; }

        public DateTime? HiddenAt { get; set; }

        // Question résolue : id du commentaire marqué comme solution (null sinon).
        public int? AcceptedAnswerId { get; set; }

        [Required]
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public DateTime? UpdatedAt { get; set; }

        // Horodatage UTC de la dernière activité (création, commentaire, réaction). Base de
        // temps du tri « Recent » et du score « Hot ». Initialisé à CreatedAt à l'insertion.
        [Required]
        public DateTime LastActivityAt { get; set; }

        public ICollection<CodeSnippet> CodeSnippets { get; set; } = new List<CodeSnippet>();

        [JsonIgnore]
        public ICollection<Comment> Comments { get; set; } = new List<Comment>();

        [JsonIgnore]
        public ICollection<Reaction> Reactions { get; set; } = new List<Reaction>();

        [JsonIgnore]
        public ICollection<Vote> Votes { get; set; } = new List<Vote>();

        [JsonIgnore]
        public ICollection<TopicTag> TopicTags { get; set; } = new List<TopicTag>();
    }
}
