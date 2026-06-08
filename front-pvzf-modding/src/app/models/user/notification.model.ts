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
}

/**
 * Parse `metadataJson` en dictionnaire de paramètres d'interpolation.
 * Tolérant : null / JSON invalide / valeur non-objet -> dictionnaire vide.
 * Les valeurs sont coercées en `string` (ngx-translate interpole des strings).
 */
/** Préfixe des clés i18n par type de notification. */
export const NOTIFICATION_TYPE_KEY_PREFIX = 'notifications.types.';

/** Clé i18n d'un type de notification (`notifications.types.<type>`). */
export function notificationTypeKey(type: string): string {
  return `${NOTIFICATION_TYPE_KEY_PREFIX}${type}`;
}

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
