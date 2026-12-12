import { UserPreview, ServiceResult } from '../user/friend.model';
import { ContentTranslation } from '../tutorial/tutorial.model';

export type { ServiceResult, UserPreview, ContentTranslation };

/** Carrier pour les commandes qui renvoient une donnée (ex: slug du topic créé). */
export interface ServiceResultData<T> extends ServiceResult {
  data?: T | null;
}

// --- Enums (sérialisés snake_case dans les bodys JSON) ---
export type TopicType = 'tutorial' | 'question';
export type TopicStatus = 'draft' | 'published' | 'archived';
export type ReactionType = 'thumbs_up' | 'thumbs_down' | 'heart' | 'tada' | 'rocket' | 'eyes' | 'bug';
/** Vote up/down de l'utilisateur courant sur un commentaire (PP-F2). */
export type CommentVote = 'up' | 'down' | 'none';
export type ReactionTarget = 'topic' | 'comment';
/** Bindé par nom en query string (insensible à la casse). */
export type TopicSort = 'Recent' | 'Popular' | 'MostCommented' | 'Hot' | 'Top' | 'Unanswered';

// --- DTOs de sortie ---
export interface CodeSnippetDto {
  id: number;
  title?: string | null;
  fileName?: string | null;
  language: string;
  code: string;
  order: number;
}

export interface ReactionSummary {
  type: ReactionType;
  count: number;
  reactedByMe: boolean;
}

export interface TopicListItem {
  id: number;
  slug: string;
  title: string;
  type: TopicType;
  excerpt?: string | null;
  author: UserPreview;
  categoryName?: string | null;
  /** Slug de la catégorie : clé de traduction `categories.<slug>` (cf. `categoryLabel`). */
  categorySlug?: string | null;
  tags: string[];
  commentCount: number;
  reactionCount: number;
  isPinned: boolean;
  isLocked: boolean;
  isResolved: boolean;
  createdAt: string;
  /** Code BCP-47 de la langue du contenu. */
  language: string;
  /** Score net des votes (upvotes - downvotes). */
  score: number;
  /**
   * Nombre de consultations du sujet. Optionnel : exposé sur `TopicDetail`,
   * pas encore garanti par l'API de liste — masquer le compteur si absent.
   */
  viewCount?: number | null;
  /**
   * Vote de l'utilisateur courant sur ce sujet (+1, -1, ou null s'il n'a pas voté).
   * Optionnel tant que l'API de liste ne le projette pas : sans lui, l'upvote
   * inline reste affiché mais en lecture seule (pas d'état « mine »).
   */
  myVote?: VoteValue | null;
  /**
   * Sujet « chaud » (forte activité récente). Optionnel : tant que le back ne
   * calcule pas `isHot` sur la liste, le badge Hot reste masqué.
   */
  isHot?: boolean | null;
  /**
   * Statut de publication. Une liste publique ne renvoie que des sujets publiés ; un brouillon
   * n'apparaît que pour son auteur (« Mes brouillons ») ou un ADMIN+ (file de modération).
   */
  status?: TopicStatus;
}

/** Valeur d'un vote : +1 (up), -1 (down), ou null (aucun vote de l'utilisateur). */
export type VoteValue = 1 | -1;

/** Réponse de l'endpoint de vote : score net recalculé + vote courant de l'appelant. */
export interface VoteResult {
  score: number;
  myVote: VoteValue | null;
}

export interface TopicDetail {
  id: number;
  slug: string;
  title: string;
  type: TopicType;
  status: TopicStatus;
  bodyMarkdown: string;
  author: UserPreview;
  categoryName?: string | null;
  /** Slug de la catégorie : clé de traduction `categories.<slug>` (cf. `categoryLabel`). */
  categorySlug?: string | null;
  tags: string[];
  snippets: CodeSnippetDto[];
  reactions: ReactionSummary[];
  viewCount: number;
  /** Score net des votes (upvotes - downvotes). */
  score: number;
  /** Vote de l'utilisateur courant : +1, -1, ou null s'il n'a pas voté. */
  myVote: VoteValue | null;
  isPinned: boolean;
  isLocked: boolean;
  acceptedAnswerId?: number | null;
  createdAt: string;
  updatedAt?: string | null;
  /** Code BCP-47 de la langue du contenu. */
  language: string;
  /** Identifiant du groupe de traductions partagé entre langues (si lié). */
  translationGroupId?: string;
  /** Autres variantes publiées du même groupe (self exclu ; vide si aucune). */
  translations?: ContentTranslation[];
  /** Masqué par la modération (visible en clair seulement par le staff). */
  isHidden?: boolean;
  /** Motif de masquage (renseigné si `isHidden`). */
  hiddenReason?: string | null;
  /**
   * Sujet enregistré (bookmark) par l'utilisateur courant.
   * Optionnel tant que l'endpoint favori n'est pas livré : sans lui, le bouton
   * « Save » reste masqué (UI dégradée proprement).
   */
  isSaved?: boolean | null;
  /**
   * Sujet « chaud » (forte activité récente). Optionnel : badge Hot masqué tant
   * que le back ne le projette pas.
   */
  isHot?: boolean | null;
}

/** Critère de tri des fils de commentaires (bindé par nom, insensible à la casse). */
export type CommentSort = 'Top' | 'Newest';

export interface CommentDto {
  id: number;
  parentCommentId?: number | null;
  author: UserPreview;
  bodyMarkdown?: string | null;
  isDeleted: boolean;
  /** Masqué par la modération (visible en clair seulement par le staff). */
  isHidden?: boolean;
  /** Motif de masquage (renseigné si `isHidden`). */
  hiddenReason?: string | null;
  isAcceptedAnswer: boolean;
  reactions: ReactionSummary[];
  /** Score net du commentaire = #thumbs_up − #thumbs_down (PP-F2). */
  score: number;
  /** Vote de l'utilisateur courant sur ce commentaire (PP-F2). */
  myVote: CommentVote;
  createdAt: string;
  updatedAt?: string | null;
  replies: CommentDto[];
}

export interface CategoryDto {
  id: number;
  slug: string;
  name: string;
  description?: string | null;
  order: number;
}

export interface TagDto {
  id: number;
  slug: string;
  name: string;
}

// --- DTOs d'entrée ---
export interface CodeSnippetInput {
  title?: string;
  fileName?: string;
  language: string;
  code: string;
  order: number;
}

export interface CreateTopicRequest {
  title: string;
  type: TopicType;
  bodyMarkdown: string;
  excerpt?: string;
  categoryId?: number;
  tags?: string[];
  snippets?: CodeSnippetInput[];
  publish: boolean;
  /** Langue du contenu (BCP-47). Si absent, le back retient la préférence de l'auteur. */
  language?: string;
}

export interface UpdateTopicRequest {
  title?: string;
  bodyMarkdown?: string;
  excerpt?: string;
  categoryId?: number;
  tags?: string[];
  snippets?: CodeSnippetInput[];
  language?: string;
}

export interface CreateCommentRequest {
  bodyMarkdown: string;
  parentCommentId?: number;
}

export interface UpdateCommentRequest {
  bodyMarkdown: string;
}

export interface ToggleReactionRequest {
  target: ReactionTarget;
  targetId: number;
  type: ReactionType;
}

export interface TopicQuery {
  limit?: number;
  offset?: number;
  type?: TopicType;
  category?: string;
  tag?: string;
  search?: string;
  author?: string;
  sort?: TopicSort;
  /** Restreint la liste aux sujets de l'utilisateur courant (brouillons inclus). */
  mine?: boolean;
  /** Filtre par statut, uniquement pris en compte côté back quand `mine` est vrai. */
  status?: TopicStatus;
  /** Filtre par langue de contenu (BCP-47). Absent => langue de l'appelant côté back. */
  language?: string;
  /** Désactive le filtre par langue (vue « toutes langues »). */
  allLanguages?: boolean;
  /** Masque les questions résolues (avec réponse acceptée). Sans effet sur les tutoriels. */
  hideResolved?: boolean;
}

export interface CreateCategoryRequest {
  name: string;
  description?: string;
  order: number;
}

export interface UpdateCategoryRequest {
  name?: string;
  description?: string;
  order?: number;
}
