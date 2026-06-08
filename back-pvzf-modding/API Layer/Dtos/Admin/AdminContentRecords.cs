namespace BoilerplateJWT.API_Layer.Dtos.Admin
{
    /// <summary>Type de contenu modérable dans le flux d'un utilisateur.</summary>
    public enum AdminContentType { Topic, Comment }

    /// <summary>
    /// Élément du flux chronologique fusionné (topics + commentaires) d'un utilisateur,
    /// vue admin. <c>Title</c>/<c>TopicSlug</c> sont renseignés pour les topics ; pour un
    /// commentaire, <c>TopicSlug</c> pointe le topic parent.
    /// </summary>
    public record AdminUserContentItem(
        string Type,
        int Id,
        string? Title,
        string Excerpt,
        DateTime CreatedAt,
        bool IsDeleted,
        string? TopicSlug);
}
