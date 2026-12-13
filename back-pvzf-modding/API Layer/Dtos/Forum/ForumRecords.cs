using BoilerplateJWT.API_Layer.Dtos.Users;
using BoilerplateJWT.Domain.Entities.Forum;

namespace BoilerplateJWT.API_Layer.Dtos.Forum
{
    // --- Entrées ---

    public record CreateTopicRequest(
        string Title,
        TopicType Type,
        string BodyMarkdown,
        string? Excerpt,
        int? CategoryId,
        IReadOnlyList<string>? Tags,
        IReadOnlyList<CodeSnippetInput>? Snippets,
        bool Publish,           // false => brouillon (Draft)
        string? Language = null); // null => PreferredLanguage de l'auteur

    public record UpdateTopicRequest(
        string? Title, string? BodyMarkdown, string? Excerpt,
        int? CategoryId, IReadOnlyList<string>? Tags,
        IReadOnlyList<CodeSnippetInput>? Snippets,
        string? Language = null);

    public record CodeSnippetInput(string? Title, string? FileName, string Language, string Code, int Order);

    public record CreateCommentRequest(string BodyMarkdown, int? ParentCommentId);
    public record UpdateCommentRequest(string BodyMarkdown);

    public record ToggleReactionRequest(ReactionTarget Target, int TargetId, ReactionType Type);
    public enum ReactionTarget { Topic, Comment }

    /// <summary>Vote sur un topic : Value = +1 (up) ou -1 (down).</summary>
    public record CastVoteRequest(short Value);

    /// <summary>État du vote d'un topic après application : score cumulé + vote de l'appelant.</summary>
    public record VoteState(int Score, int? MyVote);

    /// <summary>État du bookmark d'un topic après bascule (toggle save).</summary>
    public record BookmarkState(bool IsSaved);

    public record TopicQuery(
        int Limit = 20, int Offset = 0,
        TopicType? Type = null, string? Category = null, string? Tag = null,
        string? Search = null, string? Author = null,
        TopicSort Sort = TopicSort.Recent,
        bool Mine = false, TopicStatus? Status = null,
        string? Language = null, bool AllLanguages = false,
        bool HideResolved = false);
    public enum TopicSort { Recent, Popular, MostCommented, Hot, Top, Unanswered }

    /// <summary>
    /// Tri des fils de commentaires (bindé par nom, insensible à la casse).
    /// Top = par nombre de réactions décroissant puis ancienneté ; Newest = plus récents d'abord.
    /// </summary>
    public enum CommentSort { Top, Newest }

    // --- Sorties ---

    public record TopicListItem(
        int Id, string Slug, string Title, TopicType Type, string? Excerpt,
        UserPreview Author, string? CategoryName, IReadOnlyList<string> Tags,
        int CommentCount, int ReactionCount, bool IsPinned, bool IsLocked,
        bool IsResolved, DateTime CreatedAt, string Language, int Score,
        bool IsHidden = false, string? HiddenReason = null,
        TopicStatus Status = TopicStatus.Published,
        string? CategorySlug = null);

    public record TopicDetail(
        int Id, string Slug, string Title, TopicType Type, TopicStatus Status,
        string BodyMarkdown, UserPreview Author, string? CategoryName,
        IReadOnlyList<string> Tags, IReadOnlyList<CodeSnippetDto> Snippets,
        IReadOnlyList<ReactionSummary> Reactions, int ViewCount,
        bool IsPinned, bool IsLocked, int? AcceptedAnswerId,
        DateTime CreatedAt, DateTime? UpdatedAt, string Language,
        Guid? TranslationGroupId, IReadOnlyList<TopicTranslationLink> Translations,
        int Score, int? MyVote,
        bool IsHidden = false, string? HiddenReason = null,
        bool IsSaved = false,
        string? CategorySlug = null);

    /// <summary>Autre version publiée d'un même groupe de traduction de topic (hors soi-même).</summary>
    public record TopicTranslationLink(string Language, string Slug, string Title);

    public record CodeSnippetDto(int Id, string? Title, string? FileName, string Language, string Code, int Order);

    public record CommentDto(
        int Id, int? ParentCommentId, UserPreview Author, string? BodyMarkdown,
        bool IsDeleted, bool IsAcceptedAnswer,
        IReadOnlyList<ReactionSummary> Reactions,
        DateTime CreatedAt, DateTime? UpdatedAt, IReadOnlyList<CommentDto> Replies,
        int Score, CommentVote MyVote,
        bool IsHidden = false, string? HiddenReason = null);

    /// <summary>
    /// Vote up/down de l'utilisateur courant sur un commentaire (PP-F2).
    /// Sérialisé snake_case ("up" | "down" | "none") par la config JSON globale.
    /// </summary>
    public enum CommentVote { None, Up, Down }

    // Compteur agrégé + ce que l'utilisateur courant a posé.
    public record ReactionSummary(ReactionType Type, int Count, bool ReactedByMe);

    /// <summary>
    /// Réponse de l'upload d'une image de forum (POST /api/forum/media). <c>Url</c> = chemin relatif
    /// du WebP pleine taille (servi statiquement ; repli sur l'original si la génération a échoué) ;
    /// <c>Alt</c> = écho du texte alternatif fourni (a11y, le front l'injecte dans le markdown).
    /// Feature 02 (Sharp/SEO) : <c>Srcset</c> (vide si repli) + <c>Width</c>/<c>Height</c> de l'original
    /// permettent un rendu &lt;img srcset&gt; responsive et la réservation d'espace (CLS).
    /// </summary>
    public record ForumMediaUploadResponse(string Url, string? Alt, string Srcset, int Width, int Height);
}
