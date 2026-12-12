using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using BoilerplateJWT.Domain.Entities.Users;

namespace BoilerplateJWT.Domain.Entities.AuthTokens
{
    public class RefreshToken
    {
        [Key]
        public int Id { get; set; }

        [Required, StringLength(64)]
        public required string Token { get; set; }

        [Required]
        public required DateTime ExpiresAt { get; set; }

        /// <summary>
        /// Échéance absolue de la session, fixée à la connexion et héritée à chaque rotation :
        /// <see cref="ExpiresAt"/> ne la dépasse jamais.
        /// </summary>
        [Required]
        public required DateTime SessionExpiresAt { get; set; }

        [ForeignKey(nameof(UserId))]
        public int UserId { get; set; }
        public User User { get; set; } = null!;
    }
}