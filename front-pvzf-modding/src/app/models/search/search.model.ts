import { TopicListItem } from '../forum/forum.model';

/** Périmètre de la recherche unifiée. */
export type SearchScope = 'all' | 'tutorial' | 'forum';

/** Mini-cours renvoyé par /api/search (contrat back camelCase). */
export interface LessonSearchItem {
  slug: string;
  title: string;
  moduleSlug: string;
  moduleTitle: string;
  language: string;
  readingMinutes?: number | null;
}

/** Tag populaire avec son volume d'usage. */
export interface SearchTag {
  tag: string;
  count: number;
}

/** Résultat agrégé de la recherche unifiée. */
export interface SearchResult {
  lessons: LessonSearchItem[];
  topics: TopicListItem[];
  tags: SearchTag[];
}
