/**
 * Politique de cache HTTP du serveur SSR (`server.ts`), isolée ici pour être testée.
 *
 * - Sorties hachées du build (`main-*.js`, `chunk-*.js`, `styles-*.css`, `media/`) : leur
 *   nom change avec leur contenu, donc un an sans revalidation (`immutable`).
 * - Catalogues i18n : nom stable mais contenu livré à chaque déploiement, revalidés à chaque
 *   usage (ETag, 304 si inchangés) pour ne jamais servir de clés obsolètes.
 * - Autres assets à nom stable (polices, sprites, icônes) : un jour, puis revalidation en
 *   arrière-plan pendant une semaine.
 */
const HASHED_BUILD_OUTPUT =
  /(?:^|[\\/])(?:main|chunk|polyfills|styles|scripts)-[\w-]{8}\.(?:js|css)$|[\\/]media[\\/]/;
const I18N_CATALOG = /[\\/]assets[\\/]i18n[\\/][^\\/]+\.json$/;

export const IMMUTABLE_CACHE_CONTROL = 'public, max-age=31536000, immutable';
export const REVALIDATE_CACHE_CONTROL = 'no-cache';
export const STABLE_ASSET_CACHE_CONTROL = 'public, max-age=86400, stale-while-revalidate=604800';

/**
 * Pages HTML rendues par le SSR : propres à la requête (nonce CSP, langue), jamais
 * stockées par un cache partagé ; le navigateur peut les garder mais doit revalider.
 */
export const HTML_CACHE_CONTROL = 'private, no-cache';

/** `Cache-Control` d'un fichier statique de `browser/`, d'après son chemin disque. */
export function staticCacheControl(filePath: string): string {
  if (HASHED_BUILD_OUTPUT.test(filePath)) return IMMUTABLE_CACHE_CONTROL;
  if (I18N_CATALOG.test(filePath)) return REVALIDATE_CACHE_CONTROL;
  return STABLE_ASSET_CACHE_CONTROL;
}
