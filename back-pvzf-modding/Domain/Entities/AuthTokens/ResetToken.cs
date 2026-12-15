using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using BoilerplateJWT.Domain.Entities.Users;

namespace BoilerplateJWT.Domain.Entities.AuthTokens
{
    public class ResetToken
    {
        [Key]
        public int Id { get; set; }

        [Required, StringLength(64)]
        public required string Token { get; init; }

        /// <summary>Durée de validité d'un jeton de réinitialisation, reprise par l'e-mail qui le porte.</summary>
        public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(15);

        [Required]
        public DateTime ExpirationDate { get; init; } = DateTime.UtcNow.Add(Lifetime);

        // Foreign key vers User
        [ForeignKey(nameof(User))]
        public required int UserId { get; set; }
        public required User User { get; set; }

        public bool IsExpired()
        {
            return DateTime.UtcNow > ExpirationDate;
        }
    }
}
