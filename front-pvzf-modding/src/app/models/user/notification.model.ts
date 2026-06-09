/**
 * Notification reçue du backend (REST ou push SignalR).
 *
 * IMPORTANT i18n : le champ `message` est un fallback anglais figé côté backend.
 * Il NE DOIT PAS être affiché tel quel quand le `type` est connu : on rend à la
 * place la clé `notifications.types.<type>` interpolée avec les paramètres parsés
 * depuis `metadataJson`. `message` ne sert que de repli pour un type inconnu.
 */
export interface NotificationDto {
  id: number;
  type: string;
  message: string;
  link: string | null;
  /** JSON sérialisé des paramètres d'interpolation i18n (peut être null). */
  metadataJson: string | null;
  isRead: boolean;
  createdAt: string;
  /**
   * Rôle de l'acteur à l'origine de la notification (réservé item 31).
   * Optionnel : non encore émis par le backend -> le `RoleBadge` ne s'affiche
   * que lorsque la valeur est présente (dégradation gracieuse).
   */
  actorRole?: string | null;
}

/**
 * Familles visuelles de notifications (pastille colorée + filtres).
 * Découplé des `type` backend réels : plusieurs `type` peuvent partager une
 * famille (ex. `topic_comment` et `comment_reply` -> `reply`).
 */
export type NotificationFamily =
  | 'reply'
  | 'reaction'
  | 'mention'
  | 'message'
  | 'moderation'
  | 'announce';

/**
 * Mappe un `type` backend vers sa famille visuelle. Repli sur `reply`
 * (pastille neutre « bulle ») pour tout type inconnu.
 */
export function notificationFamily(type: string): NotificationFamily {
  switch (type) {
    case 'topic_comment':
    case 'comment_reply':
      return 'reply';
    case 'topic_vote':
      return 'reaction';
    case 'friend_request':
    case 'friend_accept':
      return 'mention';
    case 'new_message':
      return 'message';
    case 'content_hidden':
    case 'account_frozen':
    case 'account_unfrozen':
      return 'moderation';
    case 'announcement':
      return 'announce';
    default:
      return 'reply';
  }
}

/** Préfixe des clés i18n par type de notification. */
export const NOTIFICATION_TYPE_KEY_PREFIX = 'notifications.types.';

/** Clé i18n d'un type de notification (`notifications.types.<type>`). */
export function notificationTypeKey(type: string): string {
  return `${NOTIFICATION_TYPE_KEY_PREFIX}${type}`;
}

/** Descripteur d'icône d'une famille : image (assets) ou glyphe de repli. */
export interface NotificationIcon {
  /** Chemin d'image dans `/assets/pvzf/` (prioritaire). */
  img?: string;
  /** Glyphe de repli si pas d'image. */
  emoji?: string;
}

/**
 * Icône d'une famille de notification (pastille colorée).
 * Décoratif : la classe `n-type-<family>` porte la couleur de fond.
 */
export function notificationIcon(family: NotificationFamily): NotificationIcon {
  switch (family) {
    case 'reply':
      return { img: 'bubble.png' };
    case 'reaction':
      return { img: 'sun.png' };
    case 'mention':
      return { emoji: '@' };
    case 'message':
      return { emoji: '✉' };
    case 'moderation':
      return { img: 'panneau.png' };
    case 'announce':
      return { img: 'warning.png' };
  }
}

/**
 * Parse `metadataJson` en dictionnaire de paramètres d'interpolation.
 * Tolérant : null / JSON invalide / valeur non-objet -> dictionnaire vide.
 * Les valeurs sont coercées en `string` (ngx-translate interpole des strings).
 */
export function parseMetadata(json: string | null): Record<string, string> {
  if (!json) return {};
  try {
    const parsed = JSON.parse(json);
    if (!parsed || typeof parsed !== 'object' || Array.isArray(parsed)) return {};
    const out: Record<string, string> = {};
    for (const [key, value] of Object.entries(parsed)) {
      if (value === null || value === undefined) continue;
      out[key] = String(value);
    }
    return out;
  } catch {
    return {};
  }
}
