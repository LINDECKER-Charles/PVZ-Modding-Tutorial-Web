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
        Bug
    }

    /// <summary>Cycle de vie d'un signalement de sujet (cf. feature 26 / modération 05).</summary>
    public enum ReportStatus
    {
        Open,
        Resolved
    }
}
