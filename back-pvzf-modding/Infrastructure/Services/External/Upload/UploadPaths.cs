namespace BoilerplateJWT.Infrastructure.Services.External.Upload
{
    /// <summary>
    /// Résolution d'un chemin relatif <c>uploads/…</c> (issu d'un contenu, donc non fiable) en
    /// chemin absolu confiné à <c>wwwroot/uploads</c>. Point unique du garde-fou anti traversée
    /// pour toute lecture, copie ou suppression de média désigné par une référence.
    /// </summary>
    public static class UploadPaths
    {
        public const string RootFolder = "uploads";

        /// <summary>
        /// Vrai si <paramref name="relativePath"/> désigne un emplacement strictement sous
        /// <c>{webRoot}/uploads/</c> ; <paramref name="fullPath"/> est alors le chemin absolu.
        /// </summary>
        public static bool TryResolve(string webRoot, string? relativePath, out string fullPath)
        {
            fullPath = string.Empty;
            if (string.IsNullOrWhiteSpace(relativePath))
                return false;

            string normalized = relativePath.Replace('/', Path.DirectorySeparatorChar)
                                            .Replace('\\', Path.DirectorySeparatorChar)
                                            .TrimStart(Path.DirectorySeparatorChar);

            string root = Path.GetFullPath(Path.Combine(webRoot, RootFolder));
            string rootWithSeparator = root.EndsWith(Path.DirectorySeparatorChar)
                ? root
                : root + Path.DirectorySeparatorChar;
            string candidate = Path.GetFullPath(Path.Combine(webRoot, normalized));

            if (!candidate.StartsWith(rootWithSeparator, StringComparison.OrdinalIgnoreCase))
                return false;

            fullPath = candidate;
            return true;
        }
    }
}
