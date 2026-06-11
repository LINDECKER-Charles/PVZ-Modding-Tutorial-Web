import { UserModel } from '../../../../models/user/user.model';
import { UserContentItem } from '../../../../models/admin/admin-user-content.model';

/** Onglets de la fiche utilisateur admin. */
export type AdminUserDetailTab = 'details' | 'content' | 'messages' | 'media' | 'activity';

/**
 * État d'une vignette média : récupérée via l'aperçu authentifié
 * (`GET /api/admin/users/{userId}/media/file`) en blob → objectURL, plutôt que par son
 * URL publique (diffusion statique non garantie en production ; endpoint média de
 * messagerie réservé aux membres). Indexée par chemin de stockage relatif.
 */
export type MediaThumbState = { status: 'loading' | 'ok' | 'error'; url?: string };

/** Classe de pill de rôle de la charte (`.role-*`). */
export function rolePillClass(role: string): string {
  switch (role) {
    case 'ADMIN':
    case 'SUPER_ADMIN':
      return 'role-admin';
    case 'MODDEUR':
    case 'MODERATEUR':
      return 'role-moddeur';
    default:
      return 'role-user';
  }
}

/** Classe de pill de statut (actif / gelé / banni) dérivée du rôle. */
export function statusPillClass(role: string): string {
  return role === 'BANNED' ? 'st-banned' : 'st-active';
}

/** Initiale d'avatar (fallback monogramme). */
export function userInitial(u: UserModel): string {
  return (u.username || u.email || '?').charAt(0).toUpperCase();
}

/**
 * Champs d'affichage seul renvoyés par l'entité `getUser` (langue, dates) mais
 * non déclarés sur `UserModel` (modèles hors périmètre). Lecture défensive
 * sans modifier le modèle partagé.
 */
export function extraField(
  user: UserModel | null,
  key: 'language' | 'createdAt' | 'lastActivity',
): string | null {
  const u = user as (UserModel & Record<string, unknown>) | null;
  const v = u?.[key];
  return typeof v === 'string' && v.length ? v : null;
}

/** Clé `${type}:${id}` d'un item de contenu (suivi suppression / track). */
export function contentItemKey(item: UserContentItem): string {
  return `${item.type}:${item.id}`;
}

/** Nombre de pages (minimum 1). */
export function pageCount(total: number, pageSize: number): number {
  return Math.max(1, Math.ceil(total / pageSize));
}

/** Premier index 1-based de la page courante (0 si liste vide). */
export function pageRangeFrom(page: number, pageSize: number, total: number): number {
  return total === 0 ? 0 : (page - 1) * pageSize + 1;
}

/** Dernier index 1-based de la page courante. */
export function pageRangeTo(page: number, pageSize: number, total: number): number {
  return Math.min(page * pageSize, total);
}
