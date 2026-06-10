namespace BoilerplateJWT.Domain.Entities.Forum
{
    public enum TopicType
    {
        Tutorial,
        Question
    }

    public enum TopicStatus
    {
        Draft,
        Published,
        Archived   // Archived = masqué/modéré
    }

    public enum ReactionType
    {
        ThumbsUp,
        Heart,
        Tada,
        Rocket,
        Eyes,
        Bug,
        // Vote négatif sur commentaire (PP-F2). Stocké en string snake_case
        // ("thumbs_down") via SnakeCaseLowerEnumConverter : aucune migration de
        // schéma (varchar(20), nouvelle valeur uniquement). Mutuellement exclusif
        // avec ThumbsUp sur un commentaire (cf. ReactionService.Toggle).
        ThumbsDown
    }

    /// <summary>Cycle de vie d'un signalement (cf. feature 26/34 / modération 05).</summary>
    public enum ReportStatus
    {
        Open,
        Resolved,
        Rejected
    }

    /// <summary>Nature de la cible d'un signalement polymorphe (cf. feature 34).</summary>
    public enum ReportTargetType
    {
        Topic,
        Comment,
        Message
    }
}
