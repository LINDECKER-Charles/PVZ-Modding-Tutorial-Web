import { UserPreview, ServiceResult } from '../user/friend.model';

export type { ServiceResult, UserPreview };

/** Carrier pour les commandes qui renvoient une donnée (ex: slug du topic créé). */
export interface ServiceResultData<T> extends ServiceResult {
  data?: T | null;
}

// --- Enums (sérialisés snake_case dans les bodys JSON) ---
export type TopicType = 'tutorial' | 'question';
export type TopicStatus = 'draft' | 'published' | 'archived';
export type ReactionType = 'thumbs_up' | 'heart' | 'tada' | 'rocket' | 'eyes' | 'bug';
export type ReactionTarget = 'topic' | 'comment';
/** Bindé par nom en query string (insensible à la casse). */
export type TopicSort = 'Recent' | 'Popular' | 'MostCommented';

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
  tags: string[];
  commentCount: number;
  reactionCount: number;
  isPinned: boolean;
  isLocked: boolean;
  isResolved: boolean;
  createdAt: string;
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
  tags: string[];
  snippets: CodeSnippetDto[];
  reactions: ReactionSummary[];
  viewCount: number;
  isPinned: boolean;
  isLocked: boolean;
  acceptedAnswerId?: number | null;
  createdAt: string;
  updatedAt?: string | null;
}

export interface CommentDto {
  id: number;
  parentCommentId?: number | null;
  author: UserPreview;
  bodyMarkdown?: string | null;
  isDeleted: boolean;
  isAcceptedAnswer: boolean;
  reactions: ReactionSummary[];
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
}

export interface UpdateTopicRequest {
  title?: string;
  bodyMarkdown?: string;
  excerpt?: string;
  categoryId?: number;
  tags?: string[];
  snippets?: CodeSnippetInput[];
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
