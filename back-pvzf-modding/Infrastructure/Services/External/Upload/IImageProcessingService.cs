namespace BoilerplateJWT.Infrastructure.Services.External.Upload
{
    /// <summary>
    /// Résultat de la génération des dérivés d'une image uploadée.
    /// <para>
    /// <see cref="PrimaryUrl"/> est le chemin relatif (servi statiquement) du WebP pleine taille,
    /// destiné à devenir l'URL principale renvoyée au client. <see cref="Srcset"/> est la valeur
    /// prête à l'emploi pour l'attribut <c>srcset</c> (variantes de largeur + pleine taille).
    /// <see cref="Width"/>/<see cref="Height"/> sont les dimensions de l'ORIGINAL (avant downscale),
    /// utiles pour réserver l'espace de rendu (CLS) côté front.
    /// </para>
    /// </summary>
    public sealed record ImageDerivativesResult(
        string PrimaryUrl,
        string Srcset,
        int Width,
        int Height);

    /// <summary>
    /// Génère des formats alternatifs optimisés (WebP) à partir d'une image déjà écrite sous
    /// <c>wwwroot</c>. Encodage WebP uniquement (ImageSharp n'encode pas l'AVIF nativement et on
    /// refuse d'ajouter une dépendance native). Produit toujours le WebP pleine taille plus des
    /// variantes de largeur (downscale, jamais d'upscale) pour le <c>srcset</c>.
    /// </summary>
    public interface IImageProcessingService
    {
        /// <summary>
        /// À partir du chemin RELATIF de l'original déjà écrit (ex. <c>uploads/forum-media/&lt;guid&gt;.png</c>),
        /// lit le fichier sous <c>wwwroot</c> et génère le WebP pleine taille + les variantes downscale.
        /// <para>
        /// Idempotent : un dérivé déjà présent n'est pas régénéré. Résilient : en cas d'échec
        /// (format illisible, I/O…), logge et retombe sur l'original — l'appelant reçoit alors un
        /// résultat pointant vers l'original (pas de WebP, srcset vide), l'upload ne doit jamais
        /// échouer à cause du traitement d'image.
        /// </para>
        /// </summary>
        Task<ImageDerivativesResult> GenerateDerivativesAsync(string relativeOriginalPath);

        /// <summary>
        /// Variante de <see cref="GenerateDerivativesAsync(string)"/> avec des largeurs cibles
        /// EXPLICITES, destinée aux cas où les tailles par défaut (orientées illustrations
        /// forum/tuto) ne conviennent pas — typiquement les avatars (petits, ex. 32/64/128).
        /// <para>
        /// Le carré n'est pas imposé ici : on conserve la sémantique downscale-par-largeur du
        /// pipeline existant (ratio préservé, jamais d'upscale). Les <paramref name="targetWidths"/>
        /// sont dédupliquées et triées en interne. Mêmes garanties d'idempotence et de résilience.
        /// </para>
        /// </summary>
        Task<ImageDerivativesResult> GenerateDerivativesAsync(
            string relativeOriginalPath,
            IReadOnlyCollection<int> targetWidths);

        /// <summary>
        /// Résout — et génère À LA DEMANDE si nécessaire — le dérivé WebP de
        /// <paramref name="relativeOriginalPath"/> dont le côté long est borné à
        /// <paramref name="maxDimension"/> px (ratio préservé, jamais d'upscale), nommé
        /// <c>&lt;base&gt;.&lt;maxDimension&gt;.webp</c> à côté de l'original (même convention que
        /// les dérivés d'upload : nettoyage/déplacement existants inchangés).
        /// <para>
        /// Cache disque : un dérivé existant et à jour (mtime &gt;= original) est réutilisé tel quel ;
        /// il est régénéré si l'original est plus récent. La génération est sérialisée par dérivé
        /// (deux requêtes concurrentes n'encodent pas deux fois) et l'écriture est atomique
        /// (temp + move). Couvre les originaux historiques jamais passés par le pipeline d'upload
        /// (cf. FIX-12 P2-Lighthouse-1) sans migration.
        /// </para>
        /// <para>
        /// Retourne le chemin RELATIF du fichier à servir : le dérivé, ou l'original lui-même s'il
        /// est déjà un WebP qui tient dans la cible. Retourne <c>null</c> en cas d'échec (original
        /// absent/corrompu, chemin hors wwwroot, I/O) — l'appelant retombe alors sur l'original.
        /// </para>
        /// </summary>
        Task<string?> GetOrCreateVariantAsync(string relativeOriginalPath, int maxDimension);
    }
}
