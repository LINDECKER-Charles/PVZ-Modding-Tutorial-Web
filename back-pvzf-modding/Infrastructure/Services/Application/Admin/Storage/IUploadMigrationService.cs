using BoilerplateJWT.API_Layer.Dtos.Admin;

namespace BoilerplateJWT.Infrastructure.Services.Application.Admin.Storage
{
    /// <summary>
    /// Script one-shot, idempotent, de réorganisation des uploads existants vers le schéma par
    /// utilisateur <c>uploads/users/{userId}/{catégorie}</c> (feature 40). Déplace les fichiers
    /// (+ dérivés) ET réécrit les références stockées (PdpPath, markdown forum, ImagesJson/URLs de
    /// blocs tuto, ImageUrl/Srcset des messages). Les fichiers sans auteur identifiable sont mis à
    /// l'écart sous <c>uploads/users/_orphans/</c> (jamais supprimés). Réservé SUPER_ADMIN.
    /// </summary>
    public interface IUploadMigrationService
    {
        Task<UploadMigrationReport> MigrateAsync(CancellationToken ct = default);
    }
}
