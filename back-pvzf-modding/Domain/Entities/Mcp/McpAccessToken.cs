using System.ComponentModel.DataAnnotations;
using BoilerplateJWT.Domain.Entities.Users;

namespace BoilerplateJWT.Domain.Entities.Mcp
{
    /// <summary>
    /// Jeton d'accès au serveur MCP, émis par un administrateur pour connecter une IA au site.
    /// Le secret n'est jamais stocké : seule son empreinte SHA-256 (<see cref="TokenHash"/>) est
    /// conservée, le secret en clair n'étant affiché qu'une fois à la création. Les droits
    /// effectifs sont recalculés à chaque requête à partir du rôle COURANT du propriétaire
    /// (cf. <c>McpScopes.Effective</c>) : rétrogradation, gel ou suppression ⇒ jeton inopérant.
    /// </summary>
    public class McpAccessToken
    {
        [Key]
        public int Id { get; set; }

        /// <summary>Administrateur propriétaire : identité sous laquelle l'IA agit (cascade à la suppression).</summary>
        public int OwnerId { get; set; }
        public User Owner { get; set; } = null!;

        [Required, MaxLength(100)]
        public required string Name { get; set; }

        /// <summary>Début public du secret (préfixe + 8 caractères), pour reconnaître le jeton sans le révéler.</summary>
        [Required, MaxLength(32)]
        public required string DisplayPrefix { get; set; }

        /// <summary>Empreinte SHA-256 hexadécimale du secret (critère unique de recherche).</summary>
        [Required, MaxLength(64)]
        public required string TokenHash { get; set; }

        /// <summary>Scopes accordés, séparés par des espaces (format OAuth <c>scope</c>).</summary>
        [Required, MaxLength(1000)]
        public required string Scopes { get; set; }

        /// <summary>Lecture seule globale : tout scope d'écriture est neutralisé, quels que soient les scopes accordés.</summary>
        public bool ReadOnly { get; set; }

        /// <summary>Restriction optionnelle : adresses ou plages CIDR autorisées, séparées par des virgules.</summary>
        [MaxLength(500)]
        public string? AllowedIps { get; set; }

        [Required]
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        /// <summary>Expiration obligatoire (plafonnée par <c>Mcp:MaxTokenLifetimeDays</c>).</summary>
        [Required]
        public DateTime ExpiresAt { get; set; }

        public DateTime? RevokedAt { get; set; }

        /// <summary>Administrateur ayant révoqué le jeton (information d'audit, sans contrainte).</summary>
        public int? RevokedById { get; set; }

        public DateTime? LastUsedAt { get; set; }

        [MaxLength(45)]
        public string? LastUsedIp { get; set; }

        /// <summary>Nombre de requêtes MCP authentifiées par ce jeton.</summary>
        public long UseCount { get; set; }
    }
}
