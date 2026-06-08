namespace BoilerplateJWT.Domain.Entities.Tutorial
{
    /// <summary>
    /// Cycle de vie d'un contenu pédagogique (module ou mini-cours).
    /// <c>Archived</c> = retiré de l'affichage public sans suppression.
    /// </summary>
    public enum ContentStatus
    {
        Draft,
        Published,
        Archived
    }

    /// <summary>
    /// Nature d'un bloc de contenu d'un mini-cours. Les valeurs sont sérialisées
    /// en snake_case_lower donnant <c>markdown</c> / <c>code</c> / <c>video</c> /
    /// <c>callout</c> côté API et en base.
    /// </summary>
    public enum ContentBlockType
    {
        Markdown,
        Code,
        Video,
        Callout,
        Image,
        Gallery,
        Compare
    }

    /// <summary>
    /// Hébergeur d'une vidéo embarquée. Sérialisé en <c>youtube</c> / <c>vimeo</c>
    /// (les membres sont volontairement mono-mot pour rester compatibles snake_case).
    /// </summary>
    public enum VideoProvider
    {
        Youtube,
        Vimeo
    }

    /// <summary>
    /// État de progression d'un utilisateur sur un mini-cours. Sérialisé en
    /// <c>seen</c> / <c>done</c> côté API et en base. <c>Done</c> implique <c>Seen</c>.
    /// </summary>
    public enum LessonProgressState
    {
        Seen,
        Done
    }
}
