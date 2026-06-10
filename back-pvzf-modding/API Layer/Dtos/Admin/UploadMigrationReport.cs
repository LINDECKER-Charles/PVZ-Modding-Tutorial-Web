namespace BoilerplateJWT.API_Layer.Dtos.Admin
{
    /// <summary>
    /// Rapport d'exécution du script de migration de l'arborescence des uploads vers le schéma
    /// par utilisateur (feature 40). Le script est <b>idempotent</b> : une ré-exécution après une
    /// migration complète renvoie des compteurs à zéro. <c>Errors</c> liste les références/fichiers
    /// non résolus (ex. média introuvable sur disque), sans interrompre le reste de la migration.
    /// </summary>
    public record UploadMigrationReport(
        int AvatarsMoved,
        int ForumFilesMoved,
        int LessonFilesMoved,
        int MessageFilesMoved,
        int ReferencesRewritten,
        int OrphansMoved,
        IReadOnlyList<string> Errors);
}
