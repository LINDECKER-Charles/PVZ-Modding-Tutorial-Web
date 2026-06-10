using System.ComponentModel.DataAnnotations;
using BoilerplateJWT.Domain.Entities.Users;

namespace BoilerplateJWT.Domain.Entities.Support
{
    /// <summary>Nature d'une demande de contact : signalement de problème ou retour (feedback).</summary>
    public enum ContactRequestType
    {
        Problem,
        Feedback
    }

    /// <summary>Cycle de vie d'une demande de contact côté admin.</summary>
    public enum ContactRequestStatus
    {
        New,
        Processed
    }

    /// <summary>
    /// Demande envoyée via le formulaire de contact public (footer). Cf. feature 21.
    /// Toujours persistée AVANT la tentative de notification email aux admins :
    /// un échec d'envoi ne perd jamais la demande (visible dans le panneau admin).
    /// <see cref="UserId"/> est renseigné si le visiteur était connecté (SetNull si le compte part).
    /// </summary>
    public class ContactRequest
    {
        [Key]
        public int Id { get; set; }

        [Required]
        public ContactRequestType Type { get; set; }

        /// <summary>Email de réponse fourni par le visiteur (normalisé, validé côté service).</summary>
        [Required, MaxLength(255)]
        public required string Email { get; set; }

        [Required, MaxLength(150)]
        public required string Subject { get; set; }

        [Required, MaxLength(4000)]
        public required string Message { get; set; }

        public int? UserId { get; set; }
        public User? User { get; set; }

        [Required]
        public ContactRequestStatus Status { get; set; } = ContactRequestStatus.New;

        [Required]
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}
