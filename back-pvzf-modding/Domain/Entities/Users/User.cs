using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using BoilerplateJWT.API_Layer.Dtos.Users;
using BoilerplateJWT.Domain.Entities.AuthTokens;
using BoilerplateJWT.Infrastructure.Services.Security.Email;

namespace BoilerplateJWT.Domain.Entities.Users
{
    public class User
    {
        [Key]
        public int Id { get; set; }

        [Required, MaxLength(254)]
        public required string Email { get; set; }

        [MaxLength(100)]
        public string? Username { get; set; }

        [MaxLength(255)]
        public string? PdpPath { get; set; } = "public/assets/placeholder.png";

        [Required, MaxLength(30)]
        public required string Slug { get; set; }

        // Stocke le hash bcrypt (60 octets en standard, `$2a$$...`). 72 sert de plafond
        // explicitement aligné sur la limite d'entrée imposée par PasswordPolicy
        // (MaxBcryptBytes=72) : plus personne ne peut insérer un hash anormalement long.
        [Required, MaxLength(72)]
        public required string Password { get; set; }

        [Required, MaxLength(50)]
        public string Role { get; set; } = "USER";

        // --- Gel de compte (modération) ---
        // Gel = le rôle passe à BANNED ; on conserve l'ancien rôle pour le restaurer au dégel.
        // Null = compte non gelé. Cf. feature 05 (rôle modérateur).
        [MaxLength(50)]
        public string? PreviousRole { get; set; }

        public DateTime? FrozenAt { get; set; }

        [MaxLength(500)]
        public string? FrozenReason { get; set; }

        // Langue par défaut du profil (code BCP-47 validé via SupportedLanguages),
        // détectée à l'inscription depuis Accept-Language puis modifiable.
        [Required, MaxLength(10)]
        public string PreferredLanguage { get; set; } = "en";

        [Required]
        public bool IsVerified { get; set; } = false;

        [Required]
        public bool IsPublic { get; set; } = false;

        public DateTime? SlugChangedAt { get; set; }

        // Dernière déconnexion observée du hub temps réel (UTC). Persiste l'instant où
        // l'utilisateur n'avait plus aucune connexion active (cf. PresenceService). Alimente
        // l'affichage « vu il y a X » côté messagerie. Null = jamais connecté au hub.
        public DateTime? LastSeenAt { get; set; }

        public DateTime? SupporterSince { get; set; }

        [MaxLength(255)]
        public string? StripeCustomerId { get; set; }

        [Required]
        public DateTime NextDaily { get; set; } = DateTime.UtcNow;
        
        [Required]
        public DateTime NextWeekly { get; set; } = DateTime.UtcNow;

        [Required]
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        // Relations
        public VerificationToken? VerificationToken { get; set; }
        public ResetToken? ResetToken { get; set; }
        public RefreshToken? RefreshToken { get; set; }
        [JsonIgnore]
        public List<FriendRequest> SentFriendRequests { get; set; } = new List<FriendRequest>();
        [JsonIgnore]
        public List<FriendRequest> ReceivedFriendRequests { get; set; } = new List<FriendRequest>();
        [JsonIgnore]
        public ICollection<Notification> Notifications { get; set; } = new List<Notification>();
        public void UpdateProfile(UpdateUserRequest request)
        {
            if (!string.IsNullOrWhiteSpace(request.Username))
                Username = request.Username;

            if (!string.IsNullOrWhiteSpace(request.Email))
            {
                Email = EmailNormalizer.Normalize(request.Email)!;
                IsVerified = false;
            }
            if (!string.IsNullOrEmpty(request.Password))
                Password = BCrypt.Net.BCrypt.HashPassword(request.Password);
        }

        public void UpdateProfileAdmin(UpdateUserAdminRequest request)
        {
            if (!string.IsNullOrWhiteSpace(request.Username))
                Username = request.Username;

            if (!string.IsNullOrWhiteSpace(request.Email))
            {
                Email = EmailNormalizer.Normalize(request.Email)!;
                IsVerified = false;
            }

            if (!string.IsNullOrEmpty(request.Password))
                Password = BCrypt.Net.BCrypt.HashPassword(request.Password);
        }
    }
}
