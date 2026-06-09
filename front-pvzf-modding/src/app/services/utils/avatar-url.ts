import { environment } from '../../../environments/environment';

/**
 * Résolution centralisée de l'URL d'avatar (photo de profil) consommable directement
 * dans un `<img src>`.
 *
 * Côté back, `PdpPath` est un chemin de FICHIER relatif (ex. `public/assets/x.png`),
 * jamais servi en statique : les avatars passent par l'endpoint blob public
 * `GET /api/user/public/{slug}/pdp` (non authentifié, cf. UserController). C'est le même
 * fichier que celui servi aux pages profil/admin ; on s'appuie donc sur le slug, seule
 * clé stable et présente dans tous les aperçus utilisateur (UserPreview, ConversationUser).
 *
 * Retourne `null` si aucun slug n'est disponible (le composant affiche alors le fallback
 * initiale). L'échec de chargement de l'image (404 : pas de photo) est géré par le
 * composant avatar via `(error)`.
 */
export function avatarUrlForSlug(slug: string | null | undefined): string | null {
  if (!slug) return null;
  return `${environment.apiUrl}/api/user/public/${encodeURIComponent(slug)}/pdp`;
}

/**
 * Largeurs de variantes WebP générées côté back pour les avatars (cf. feature 18 /
 * `UserUploadService.AvatarWidths`). L'endpoint blob sert la variante via `?w=<width>`
 * et retombe gracieusement sur la pleine taille si la variante demandée n'existe pas.
 */
export const AVATAR_VARIANT_WIDTHS = [32, 64, 128, 256] as const;

/**
 * Construit la valeur `srcset` (variantes blob `?w=`) pour l'avatar d'un slug, afin
 * d'afficher le format WebP optimisé à la bonne densité. Retourne `null` si aucun slug
 * n'est disponible.
 *
 * Backward-compatible : un appelant qui n'utilise que `avatarUrlForSlug` (sans srcset)
 * reste 100 % fonctionnel — le `<img src>` pleine taille suffit. Le back retombant sur
 * la pleine taille pour toute largeur absente, ce srcset reste sûr même si certaines
 * variantes n'ont pas été générées (petite image source).
 */
export function avatarSrcsetForSlug(
  slug: string | null | undefined,
  widths: readonly number[] = AVATAR_VARIANT_WIDTHS,
): string | null {
  const base = avatarUrlForSlug(slug);
  if (!base) return null;

  const entries = widths
    .filter((w) => Number.isFinite(w) && w > 0)
    .map((w) => `${base}?w=${w} ${w}w`);

  return entries.length > 0 ? entries.join(', ') : null;
}
