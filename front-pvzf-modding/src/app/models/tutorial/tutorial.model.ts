import { UserPreview, ServiceResult } from '../user/friend.model';

export type { ServiceResult, UserPreview };

/** Carrier pour les commandes qui renvoient une donnée (ex: slug créé). */
export interface ServiceResultData<T> extends ServiceResult {
  data?: T | null;
}

// --- Enums (sérialisés snake_case dans les bodys JSON) ---
export type ContentStatus = 'draft' | 'published' | 'archived';

// --- DTOs de sortie ---
export interface ModuleListItem {
  id: number;
  slug: string;
  title: string;
  summary?: string | null;
  order: number;
  language: string;
  lessonCount: number;
  status: ContentStatus;
}

export interface LessonListItem {
  id: number;
  slug: string;
  title: string;
  summary?: string | null;
  order: number;
  readingMinutes?: number | null;
  status: ContentStatus;
}

export interface ModuleDetail {
  id: number;
  slug: string;
  title: string;
  summary?: string | null;
  order: number;
  language: string;
  status: ContentStatus;
  author: UserPreview;
  createdAt: string;
  updatedAt?: string | null;
  lessons: LessonListItem[];
}

export interface LessonNav {
  slug: string;
  title: string;
}

export interface LessonDetail {
  id: number;
  slug: string;
  moduleId: number;
  moduleSlug: string;
  title: string;
  summary?: string | null;
  bodyMarkdown: string;
  order: number;
  readingMinutes?: number | null;
  status: ContentStatus;
  language: string;
  author: UserPreview;
  createdAt: string;
  updatedAt?: string | null;
  previous?: LessonNav | null;
  next?: LessonNav | null;
}

// --- DTOs d'entrée ---
export interface CreateModuleRequest {
  title: string;
  summary?: string;
  language?: string;
  publish: boolean;
}

export interface UpdateModuleRequest {
  title?: string;
  summary?: string;
  status?: ContentStatus;
}

export interface CreateLessonRequest {
  title: string;
  summary?: string;
  bodyMarkdown: string;
  publish: boolean;
}

export interface UpdateLessonRequest {
  title?: string;
  summary?: string;
  bodyMarkdown?: string;
  status?: ContentStatus;
}

export interface ReorderRequest {
  orderedIds: number[];
}

export interface TutorialQuery {
  language?: string;
  allLanguages?: boolean;
  includeDrafts?: boolean;
}

/** Langues de contenu supportées (cf. back SupportedLanguages). */
export interface TutorialLanguageOption {
  value: string;
  label: string;
}

export const TUTORIAL_LANGUAGES: readonly TutorialLanguageOption[] = [
  { value: 'fr', label: 'Français' },
  { value: 'en', label: 'English' },
  { value: 'es', label: 'Español' },
  { value: 'zh-Hans', label: '简体中文' },
  { value: 'vi', label: 'Tiếng Việt' },
  { value: 'ja', label: '日本語' },
  { value: 'ko', label: '한국어' },
  { value: 'uk', label: 'Українська' },
];
