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
