using System.Diagnostics.CodeAnalysis;
using System.Text.RegularExpressions;

namespace BoilerplateJWT.Infrastructure.Services.External.Upload
{
    /// <summary>
    /// Source d'un fichier uploadé, déterminant le sous-dossier de catégorie sous
    /// <c>uploads/users/{userId}/</c> (feature 40). Conserver la source distingue un avatar
    /// d'une image de forum dans l'inventaire d'un compte.
    /// </summary>
    public enum UploadCategory
    {
        Avatar,
        Forum,
        Lesson,
        Messages
    }

    /// <summary>
    /// Fabrique UNIQUE des chemins d'upload rangés par utilisateur (feature 40) :
    /// <c>uploads/users/{userId}/{catégorie}</c>. Tous les services d'upload et le script de
    /// migration passent par ici — aucune chaîne <c>uploads/forum-media</c> codée en dur ailleurs.
    /// <para>
    /// Anti path-traversal : l'identifiant utilisateur (et de conversation) est un entier validé
    /// <c>&gt; 0</c> ; le chemin produit est purement construit d'entiers et de libellés constants,
    /// jamais d'une valeur libre. Combiné au garde-fou « le chemin résolu reste sous
    /// <c>wwwroot/uploads</c> » de <see cref="FileUploadService"/>, il est impossible de sortir
    /// de l'arborescence d'upload.
    /// </para>
    /// </summary>
    public static class UserUploadPaths
    {
        /// <summary>Racine commune des uploads rangés par utilisateur (relatif à <c>wwwroot</c>).</summary>
        public const string Root = "uploads/users";

        /// <summary>
        /// Dossier de mise à l'écart des fichiers sans auteur identifiable (migration, feature 40) :
        /// jamais supprimés, à trier manuellement.
        /// </summary>
        public const string OrphansFolder = Root + "/_orphans";

        /// <summary>Nom de dossier constant pour une catégorie de média.</summary>
        public static string CategoryName(UploadCategory category) => category switch
        {
            UploadCategory.Avatar => "avatar",
            UploadCategory.Forum => "forum",
            UploadCategory.Lesson => "lesson",
            UploadCategory.Messages => "messages",
            _ => throw new ArgumentOutOfRangeException(nameof(category), category, "Catégorie d'upload inconnue.")
        };

        /// <summary>
        /// Dossier d'une catégorie pour un utilisateur : <c>uploads/users/{userId}/{catégorie}</c>.
        /// </summary>
        public static string For(int userId, UploadCategory category)
        {
            EnsureValidId(userId, nameof(userId));
            return $"{Root}/{userId}/{CategoryName(category)}";
        }

        /// <summary>
        /// Dossier des photos d'une conversation pour un expéditeur :
        /// <c>uploads/users/{userId}/messages/{conversationId}</c>. Le sous-bucket par conversation
        /// préserve l'isolement existant tout en regroupant les médias sous le dossier de l'auteur.
        /// </summary>
        public static string ForMessages(int userId, int conversationId)
        {
            EnsureValidId(conversationId, nameof(conversationId));
            return $"{For(userId, UploadCategory.Messages)}/{conversationId}";
        }

        /// <summary>Racine d'un utilisateur : <c>uploads/users/{userId}</c> (inventaire complet du compte).</summary>
        public static string UserRoot(int userId)
        {
            EnsureValidId(userId, nameof(userId));
            return $"{Root}/{userId}";
        }

        /// <summary>Vrai si <paramref name="relativePath"/> est déjà rangé sous la nouvelle arborescence.</summary>
        public static bool IsUserScoped(string? relativePath)
        {
            if (string.IsNullOrWhiteSpace(relativePath))
                return false;
            string normalized = relativePath.Replace('\\', '/').TrimStart('/');
            return normalized.StartsWith(Root + "/", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Vrai si <paramref name="pdpPath"/> désigne une photo de profil réellement uploadée : schéma
        /// hérité (<c>uploads/profile-pictures</c>) ou par utilisateur (<c>uploads/users/{id}/avatar</c>).
        /// Faux pour le placeholder par défaut de <see cref="Domain.Entities.Users.User.PdpPath"/>, qu'aucun
        /// fichier ne sert : l'endpoint d'avatar y répondrait 404.
        /// </summary>
        public static bool IsUploadedAvatar([NotNullWhen(true)] string? pdpPath)
        {
            if (string.IsNullOrWhiteSpace(pdpPath))
                return false;
            string normalized = pdpPath.Replace('\\', '/');
            return normalized.Contains("uploads/profile-pictures", StringComparison.OrdinalIgnoreCase)
                   || AvatarPathPattern.IsMatch(normalized);
        }

        private static readonly Regex AvatarPathPattern = new(
            $@"{Root}/\d+/{CategoryName(UploadCategory.Avatar)}/",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private static void EnsureValidId(int value, string paramName)
        {
            if (value <= 0)
                throw new ArgumentOutOfRangeException(paramName, value, "Identifiant invalide (doit être strictement positif).");
        }
    }
}
