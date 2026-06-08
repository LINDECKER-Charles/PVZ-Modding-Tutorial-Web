namespace BoilerplateJWT.API_Layer.Dtos.Users
{
    /// <summary>
    /// Projection lecture d'une notification. <c>Type</c> + <c>MetadataJson</c> portent
    /// l'i18n côté front ; <c>Message</c> n'est qu'un fallback EN neutre.
    /// </summary>
    public record NotificationDto(
        int Id,
        string Type,
        string Message,
        string? Link,
        string? MetadataJson,
        bool IsRead,
        DateTime CreatedAt);
}
