namespace BoilerplateJWT.Infrastructure.Services.Application.Admin.Logs
{
    /// <summary>
    /// Constitue une archive ZIP des fichiers de logs (système + audit) filtrés par
    /// plage de dates, écrite en flux dans le <see cref="Stream"/> fourni afin de ne
    /// jamais charger l'ensemble des logs en mémoire.
    /// </summary>
    public interface ILogArchiveService
    {
        /// <summary>
        /// Écrit l'archive dans <paramref name="output"/>. <paramref name="from"/> /
        /// <paramref name="to"/> bornent les fichiers retenus sur leur date de dernière
        /// écriture (inclusif). Retourne le nombre de fichiers archivés.
        /// </summary>
        Task<int> WriteArchiveAsync(Stream output, DateTime? from, DateTime? to, CancellationToken ct = default);
    }
}
