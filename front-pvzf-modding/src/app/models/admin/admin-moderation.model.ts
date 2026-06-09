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

// ===== FIX-3 : conversations privées d'un utilisateur (vue modération) =====

/**
 * Conversation 1-à-1 de l'utilisateur inspecté, vue modération (lecture seule).
 * `otherParticipant*` décrit l'interlocuteur ; `lastMessage*` résume le dernier échange.
 */
export interface AdminUserConversationItem {
  conversationId: number;
  otherParticipantId: number;
  otherParticipantUsername?: string | null;
  otherParticipantSlug?: string | null;
  lastMessageBody?: string | null;
  lastMessageAt?: string | null;
  messageCount: number;
}

/**
 * Message d'une conversation (envoyé OU reçu), vue modération (lecture seule).
 * `senderId` permet d'orienter la bulle (gauche/droite) selon l'utilisateur inspecté.
 */
export interface AdminConversationMessageItem {
  id: number;
  senderId: number;
  senderUsername?: string | null;
  senderSlug?: string | null;
  type: AdminMessageType;
  body: string;
  imageUrl?: string | null;
  srcset?: string | null;
  createdAt: string;
  readAt?: string | null;
}
