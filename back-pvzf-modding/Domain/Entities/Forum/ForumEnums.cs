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
}
