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
