import { UserPreview, ServiceResult } from '../user/friend.model';

export type { ServiceResult, UserPreview };

/** Carrier pour les commandes qui renvoient une donnée (ex: slug créé). */
export interface ServiceResultData<T> extends ServiceResult {
  data?: T | null;
}

// --- Enums (sérialisés snake_case dans les bodys JSON) ---
export type ContentStatus = 'draft' | 'published' | 'archived';

// --- Blocs de contenu d'une leçon ---
export type ContentBlockType =
  | 'markdown'
  | 'code'
  | 'video'
  | 'callout'
  | 'image'
  | 'gallery'
  | 'compare';
export type VideoProvider = 'youtube' | 'vimeo';

/** Image média (bloc image/gallery). `url` validé côté back (upload ou allowlist https). */
export interface MediaImage {
  /** WebP pleine taille (servi en fallback `<img src>`). */
  url: string;
  caption?: string;
  alt?: string;
  /** srcset des variantes WebP générées par Sharp (`url 480w, ...`). Rétrocompatible (optionnel). */
  srcset?: string;
  /** Dimensions intrinsèques du WebP pleine taille (anti-CLS). */
  width?: number;
  height?: number;
}

/** Paire avant/après (bloc compare). */
export interface CompareMedia {
  beforeUrl: string;
  afterUrl: string;
  beforeLabel?: string;
  afterLabel?: string;
}

/**
 * Bloc de contenu ordonné d'une leçon (contrat back camelCase).
 * Discriminé par `type` : les champs optionnels dépendent du type.
 */
export interface ContentBlock {
  id: number;
  order: number;
  type: ContentBlockType;
  /** type === 'markdown' */
  markdown?: string;
  /** type === 'code' */
  code?: string;
  language?: string;
  fileName?: string;
  /** type === 'video' */
  videoProvider?: VideoProvider;
  /** URL d'origine saisie. */
  videoUrl?: string;
  /** Identifiant extrait par le back en lecture. */
  videoId?: string;
  videoTitle?: string;
  /** type === 'callout' : id de variante (cf. allowlist CALLOUT_VARIANT_IDS). */
  calloutVariant?: string;
  /** type === 'callout' : titre optionnel (override du heading par défaut). Le corps réutilise `markdown`. */
  heading?: string;
  /** type === 'image' (1) | 'gallery' (1..12). */
  images?: MediaImage[];
  /** type === 'compare'. */
  compare?: CompareMedia;
}

/** Bloc envoyé au back (liste ordonnée complète, reconstruite côté serveur). */
export type ContentBlockInput = Omit<ContentBlock, 'id'> & { id?: number };

// --- DTOs de sortie ---
export interface ModuleListItem {
  id: number;
  slug: string;
  title: string;
  summary?: string | null;
  order: number;
  /** Langue par défaut du module (pré-remplissage, PP-T3). */
  language: string;
  lessonCount: number;
  status: ContentStatus;
  /** Langues réellement couvertes = DISTINCT(langues des mini-cours). */
  languages: string[];
}

export interface LessonListItem {
  id: number;
  slug: string;
  title: string;
  summary?: string | null;
  order: number;
  readingMinutes?: number | null;
  status: ContentStatus;
  /** Difficulté 1..3 (null = non renseignée). */
  difficulty?: number | null;
  /** Langue propre du mini-cours (PP-T3). */
  language: string;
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
  /** Identifiant du groupe de traductions partagé entre langues (si lié). */
  translationGroupId?: string;
  /** Autres variantes publiées du même groupe (self exclu ; vide si aucune). */
  translations?: ContentTranslation[];
  /** Langues dérivées des mini-cours (DISTINCT), pour les badges (PP-T3). */
  languages: string[];
}

export interface LessonNav {
  slug: string;
  title: string;
}

/**
 * Variante traduite d'un contenu (leçon / module / topic) partageant le même
 * groupe de traduction. `language` est un code BCP-47 supporté.
 */
export interface ContentTranslation {
  language: string;
  slug: string;
  title: string;
}

/**
 * Module candidat à lier comme traduction (GET .../search-for-translation) :
 * liste simple (non paginée), filtrée langue cible et hors groupe courant.
 */
export interface ModuleTranslationCandidate {
  id: number;
  slug: string;
  title: string;
  language: string;
}

/**
 * Brouillon de traduction amorcé par `POST .../translations` : nouvelle entité
 * (titre/résumé copiés du source) partageant le `TranslationGroupId` du module source.
 */
export interface CreatedTranslation {
  id: number;
  slug: string;
  language: string;
}

export interface LessonDetail {
  id: number;
  slug: string;
  moduleId: number;
  moduleSlug: string;
  title: string;
  summary?: string | null;
  /** @deprecated Lecture seule (back-compat) ; utiliser `contentBlocks`. */
  bodyMarkdown?: string;
  contentBlocks: ContentBlock[];
  order: number;
  readingMinutes?: number | null;
  status: ContentStatus;
  language: string;
  author: UserPreview;
  createdAt: string;
  updatedAt?: string | null;
  previous?: LessonNav | null;
  next?: LessonNav | null;
  /** Difficulté 1..3 (null = non renseignée). */
  difficulty?: number | null;
  /** Slug du topic forum de discussion lié, s'il existe déjà. */
  discussionTopicSlug?: string | null;
  /** Nombre de modders participant à la discussion liée. */
  discussionModderCount?: number;
  /** Identifiant du groupe de traductions partagé entre langues (si lié). */
  translationGroupId?: string;
  /** Autres variantes publiées du même groupe (self exclu ; vide si aucune). */
  translations?: ContentTranslation[];
}

// --- Historique de versions d'une leçon (MODDER+) ---

/** Entrée de liste d'historique : qui a édité, quand, numéro de version. */
export interface LessonVersionSummary {
  versionNumber: number;
  editor: UserPreview | null;
  createdAt: string;
}

/** Instantané complet d'une version, rendu en lecture seule via block-renderer. */
export interface LessonVersionDetail {
  versionNumber: number;
  title: string;
  summary?: string | null;
  difficulty?: number | null;
  blocks: ContentBlock[];
  createdAt: string;
  editor: UserPreview | null;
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
  blocks: ContentBlockInput[];
  publish: boolean;
  /** Difficulté 1..3 ; omise = non renseignée. */
  difficulty?: number;
  /** Langue du mini-cours (PP-T3) ; omise = défaut = langue du module. */
  language?: string;
}

/**
 * Mini-cours traduit fraîchement dupliqué par `POST .../lessons/{id}/translations` (PP-T3) :
 * copie brouillon (blocs inclus) dans la langue cible, même groupe de traduction.
 */
export interface CreatedLessonTranslation {
  id: number;
  slug: string;
  language: string;
}

export interface UpdateLessonRequest {
  title?: string;
  summary?: string;
  blocks?: ContentBlockInput[];
  status?: ContentStatus;
  /** Difficulté 1..3 ; omise = non renseignée. */
  difficulty?: number;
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

// --- Transfert (export / import de module) ---

/** Mode d'import : `upsert` (màj par slug) ou `create` (toujours nouveau). */
export type ImportMode = 'upsert' | 'create';

/** Entrée de prévisualisation : un module détecté dans l'archive importée. */
export interface ImportPreviewModule {
  slug: string;
  title: string;
  language: string;
  lessonCount: number;
}

/** Résultat de `POST .../import/preview` : inspection sans écriture. */
export interface ImportPreview {
  schemaVersion: string;
  compatible: boolean;
  modules: ImportPreviewModule[];
  mediaCount: number;
}

/** Action appliquée à un module lors de l'import. */
export type ImportModuleAction = 'created' | 'updated';

/** Ligne du rapport d'import : ce qui a été fait pour un module. */
export interface ImportReportModule {
  slug: string;
  action: ImportModuleAction;
  lessons: number;
  blocks: number;
}

/** Résultat de `POST .../import` : rapport transactionnel de l'import. */
export interface ImportReport {
  schemaVersion: string;
  modules: ImportReportModule[];
  mediaImported: number;
  warnings: string[];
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
