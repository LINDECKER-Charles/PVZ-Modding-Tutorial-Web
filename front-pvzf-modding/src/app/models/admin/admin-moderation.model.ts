import { LessonListItem } from '../tutorial/tutorial.model';
import { TopicListItem } from '../forum/forum.model';

/** Regroupe leçons + topics d'une section de la file de relecture admin. */
export interface AdminModerationBucket {
  lessons: LessonListItem[];
  topics: TopicListItem[];
}

/**
 * File de relecture ADMIN (GET /api/admin/moderation).
 * `needsReview` = contenu soumis à relecture ; `teamDrafts` = brouillons d'équipe.
 */
export interface AdminModerationQueue {
  needsReview: AdminModerationBucket;
  teamDrafts: AdminModerationBucket;
}

// ===== Feature 20 : modération messages privés + médias d'un utilisateur =====

/** Type d'un message privé (aligné sur la persistance back). */
export type AdminMessageType = 'text' | 'image';

/**
 * Message privé envoyé par un utilisateur, vue modération (lecture seule).
 * `imageUrl`/`srcset` pointent l'endpoint média gaté ; vides pour un message texte.
 * Les champs `otherParticipant*` décrivent l'interlocuteur (contexte de conversation).
 */
export interface AdminUserMessageItem {
  id: number;
  conversationId: number;
  type: AdminMessageType;
  body: string;
  imageUrl?: string | null;
  srcset?: string | null;
  createdAt: string;
  readAt?: string | null;
  otherParticipantId: number;
  otherParticipantUsername?: string | null;
  otherParticipantSlug?: string | null;
}

/** Page de messages privés (GET /api/admin/users/{userId}/messages), plus récent d'abord. */
export interface AdminUserMessagePage {
  items: AdminUserMessageItem[];
  total: number;
}

/** Source d'une image agrégée (sérialisée camelCase par le back). */
export type AdminMediaSource = 'forum' | 'tutorial' | 'message' | 'avatar';

/**
 * Image uploadée par un utilisateur, agrégée toutes sources confondues (lecture seule).
 * `url` est prête à l'affichage ; `resourceLink` pointe la ressource d'origine si navigable.
 */
export interface AdminUserMediaItem {
  source: AdminMediaSource;
  url: string;
  srcset?: string | null;
  createdAt: string;
  resourceLink?: string | null;
  context?: string | null;
}

/** Page de médias agrégés (GET /api/admin/users/{userId}/media), plus récent d'abord. */
export interface AdminUserMediaPage {
  items: AdminUserMediaItem[];
  total: number;
}
