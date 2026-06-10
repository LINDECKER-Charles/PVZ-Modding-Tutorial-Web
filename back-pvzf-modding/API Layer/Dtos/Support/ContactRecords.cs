using BoilerplateJWT.Domain.Entities.Support;

namespace BoilerplateJWT.API_Layer.Dtos.Support
{
    /// <summary>
    /// Corps du POST public /api/contact. <paramref name="Website"/> est un champ leurre
    /// (honeypot) : invisible dans l'UI, toute valeur non vide signe un bot et la demande
    /// est ignorée silencieusement (réponse succès, rien persisté). Cf. feature 21.
    /// </summary>
    public record CreateContactRequest(
        ContactRequestType? Type,
        string? Email,
        string? Subject,
        string? Message,
        string? Website);

    /// <summary>Demande de contact, vue admin (liste paginée GET /api/admin/contact).</summary>
    public record ContactRequestItem(
        int Id,
        ContactRequestType Type,
        string Email,
        string Subject,
        string Message,
        int? UserId,
        string? Username,
        ContactRequestStatus Status,
        DateTime CreatedAt);

    /// <summary>Corps du POST /api/admin/contact/{id}/status (marquer traité / rouvrir).</summary>
    public record UpdateContactStatusRequest(ContactRequestStatus? Status);
}
