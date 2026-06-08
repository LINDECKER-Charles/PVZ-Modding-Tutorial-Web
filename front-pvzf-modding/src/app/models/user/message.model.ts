/**
 * Modèles de la messagerie privée 1-à-1.
 *
 * Contrat figé avec le backend (cf. MessagingController) : ne pas diverger des
 * formes JSON sans synchroniser l'API. Les dates sont des ISO strings.
 */

/** Interlocuteur d'une conversation (autre que l'utilisateur courant). */
export interface ConversationUser {
  id: number;
  username: string;
  slug: string;
  avatarUrl?: string;
}

/** Aperçu d'une conversation (liste de gauche). */
export interface ConversationDto {
  id: number;
  otherUser: ConversationUser;
  lastMessageBody: string | null;
  lastMessageAt: string | null;
  unreadCount: number;
  updatedAt: string;
}

/** Message persistant d'une conversation. */
export interface MessageDto {
  id: number;
  conversationId: number;
  senderId: number;
  body: string;
  createdAt: string;
  readAt: string | null;
}

/**
 * Payload temps réel poussé sur le hub partagé (`message_received`).
 * Plus léger qu'un `MessageDto` complet : pas de `readAt`, mais porte
 * `senderName` pour un éventuel toast sans round-trip.
 */
export interface IncomingMessagePayload {
  id: number;
  conversationId: number;
  senderId: number;
  senderName: string;
  body: string;
  createdAt: string;
}

/** Réponse de `POST /api/messages/conversations/{id}/read`. */
export interface MarkReadResult {
  marked: number;
}

/** Réponse de `GET /api/messages/unread-count`. */
export interface UnreadCountResult {
  count: number;
}
