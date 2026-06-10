using System.Text.RegularExpressions;

namespace BoilerplateJWT.Infrastructure.Services.External.Upload
{
    /// <summary>
    /// Extrait les chemins relatifs de fichiers uploadés (médias forum/leçon) référencés dans un
    /// texte libre — markdown d'un topic/commentaire ou JSON <c>ImagesJson</c> / URLs de bloc tuto.
    /// Sert au nettoyage des fichiers orphelins lors de la suppression d'une ressource, à l'export
    /// de module, et au script de migration (feature 40).
    ///
    /// Reconnaît les DEUX schémas pendant la bascule (feature 40) :
    /// <list type="bullet">
    /// <item>hérité : <c>uploads/forum-media/{nom}</c>, <c>uploads/lesson-media/{nom}</c> ;</item>
    /// <item>par utilisateur : <c>uploads/users/{id}/forum/{nom}</c>, <c>uploads/users/{id}/lesson/{nom}</c>.</item>
    /// </list>
    /// (Les photos de messages ne sont PAS embarquées dans du texte — elles vivent en colonne
    /// dédiée et hors arborescence statique — donc volontairement hors de ce scan.)
    ///
    /// Le scan est volontairement tolérant : il capture toute occurrence du motif qu'elle
    /// apparaisse en markdown (<c>![alt](uploads/...)</c>), en HTML (<c>src="uploads/..."</c>),
    /// en URL absolue (<c>https://host/uploads/...</c>) ou en valeur JSON. Les doublons sont dédupliqués.
    /// </summary>
    public static class UploadReferenceScanner
    {
        // Sous-dossiers d'upload candidats au nettoyage (ancien schéma par type + nouveau schéma
        // par utilisateur). Tout autre chemin (avatars, messages) est ignoré : ces médias ont leur
        // propre cycle de vie / point d'accès.
        private const string Pattern =
            @"uploads/(?:forum-media|lesson-media|users/\d+/(?:forum|lesson))/[A-Za-z0-9._\-/]+\.(?:png|jpe?g|webp|gif)";

        private static readonly Regex Matcher =
            new(Pattern, RegexOptions.Compiled | RegexOptions.IgnoreCase);

        /// <summary>
        /// Retourne l'ensemble dédupliqué des chemins relatifs <c>uploads/...</c> référencés
        /// dans les textes fournis (markdown, JSON, URLs). Les entrées nulles/vides sont ignorées.
        /// </summary>
        public static IReadOnlyCollection<string> Scan(params string?[] sources)
        {
            var found = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (sources == null)
                return found;

            foreach (string? source in sources)
            {
                if (string.IsNullOrEmpty(source))
                    continue;

                foreach (Match m in Matcher.Matches(source))
                    found.Add(m.Value);
            }

            return found;
        }

        /// <summary>Surcharge pratique pour une collection de sources.</summary>
        public static IReadOnlyCollection<string> Scan(IEnumerable<string?> sources) =>
            Scan(sources?.ToArray() ?? Array.Empty<string?>());
    }
}
