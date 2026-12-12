/**
 * Modèles de la messagerie privée 1-à-1.
 *
 * Contrat figé avec le backend (cf. MessagingController) : ne pas diverger des
 * formes JSON sans synchroniser l'API. Les dates sont des ISO strings.
 */

/**
 * Interlocuteur d'une conversation (autre que l'utilisateur courant).
 * L'avatar est résolu côté front depuis le `slug` (cf. `app-avatar`), pas exposé par l'API.
 */
export interface ConversationUser {
  id: number;
  username: string;
  slug: string;
  /** Rôle public (`USER`/`MODDER`/`ADMIN`/`SUPER_ADMIN`) -> pastille `app-role-badge`. */
  role: string;
  /**
   * Présence : instantané serveur (registre in-memory du hub via `IPresenceTracker`)
   * au chargement, puis mis à jour en direct par l'event `presence_changed` du hub.
   */
  isOnline: boolean;
  /**
   * Dernier vu (ISO string UTC) de l'interlocuteur. `null` quand il est en ligne
   * (la présence prime) ou s'il ne s'est jamais connecté. Alimente le « vu il y a X ».
   */
  lastSeenAt: string | null;
  /** Photo de profil uploadée (sinon l'endpoint d'avatar répond 404 : initiale affichée sans requête). */
  hasAvatar?: boolean;
}

/** Aperçu d'une conversation (liste de gauche). */
export interface ConversationDto {
  id: number;
  otherUser: ConversationUser;
  lastMessageBody: string | null;
  lastMessageAt: string | null;
  unreadCount: number;
  updatedAt: string;
  /** Type du dernier message : une photo n'a pas de corps (aperçu = libellé localisé). */
  lastMessageType?: MessageType | null;
}

/** Nature d'un message : texte brut ou photo (aligné sur le back, snake_case). */
export type MessageType = 'text' | 'image';

/** Message persistant d'une conversation. */
export interface MessageDto {
  id: number;
  conversationId: number;
  senderId: number;
  /** `'text'` (défaut) ou `'image'`. Pour une image, `body` est vide. */
  type: MessageType;
  body: string;
  /**
   * URL ABSOLUE de l'endpoint média gaté (WebP pleine taille), consommable dans `<img src>`.
   * Le navigateur envoie le cookie d'auth (même origine API). `null` hors message image.
   */
  imageUrl: string | null;
  /** Chaîne `srcset` responsive (variantes WebP), URLs déjà gatées. `null` hors image / variantes absentes. */
  srcset: string | null;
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
  /** `'text'` ou `'image'`. Absent des anciens payloads -> traité comme `'text'`. */
  type?: MessageType;
  body: string;
  /** URL média gatée (message image). `null`/absent hors image. */
  imageUrl?: string | null;
  /** `srcset` responsive (message image). `null`/absent hors image. */
  srcset?: string | null;
  createdAt: string;
  /**
   * Total AUTORITATIF de non-lus du destinataire, calculé côté serveur après persistance.
   * Le store l'applique tel quel (robustesse aux events ratés/reconnexions) plutôt qu'un
   * simple incrément optimiste. Optionnel : repli sur l'incrément si absent.
   */
  unreadTotal?: number;
}

/** Statut d'un envoi d'image optimiste (bulle locale en attente de confirmation serveur). */
export type ImageUploadStatus = 'uploading' | 'error';

/**
 * Envoi d'image OPTIMISTE, vivant uniquement côté client jusqu'à confirmation serveur.
 * Source de vérité de la bulle « envoi en cours / échec » : matérialisé dès la sélection
 * du fichier, retiré du store dès que le `MessageDto` persisté est appendé au fil (succès),
 * ou conservé en `error` (avec action Réessayer) tant que l'utilisateur ne l'a pas relancé.
 *
 * Le `previewUrl` est un `URL.createObjectURL(file)` (placeholder affiché pendant l'upload),
 * révoqué à la résolution. `progress` est `null` quand l'API ne rapporte pas de progression
 * (spinner indéterminé) ; sinon 0..100 (barre déterminée).
 */
export interface PendingImageUpload {
  /** Id client-only (jamais persisté) : clé de suivi et de `track` dans le fil. */
  tempId: string;
  conversationId: number;
  /** Fichier source, conservé pour permettre le Réessayer après échec. */
  file: File;
  /** Object URL local du fichier (aperçu/placeholder). À révoquer après usage. */
  previewUrl: string;
  status: ImageUploadStatus;
  /** Progression 0..100, ou `null` si l'API n'en fournit pas (spinner indéterminé). */
  progress: number | null;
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

/**
 * Changement de présence temps réel poussé sur le hub partagé (`presence_changed`),
 * diffusé aux interlocuteurs de conversation de l'utilisateur concerné.
 */
export interface PresenceChangedPayload {
  /** Id de l'utilisateur dont la présence a changé (l'interlocuteur, jamais soi-même). */
  userId: number;
  /** Nouvel état de présence. */
  isOnline: boolean;
  /** Dernier vu (ISO UTC) quand `isOnline` est `false` ; `null` à la mise en ligne. */
  lastSeenAt: string | null;
}
