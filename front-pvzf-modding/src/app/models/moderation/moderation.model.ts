import { LessonListItem } from '../tutorial/tutorial.model';
import { TopicListItem } from '../forum/forum.model';

/** Regroupe les leçons et topics d'une section du tableau de bord modération. */
export interface ModerationBucket {
  lessons: LessonListItem[];
  topics: TopicListItem[];
}

/**
 * Tableau de bord MODDER+ (GET /api/moderation/dashboard).
 * `needsReview` n'est peuplé que pour ADMIN+ ; sinon ses listes sont vides.
 */
export interface ModerationDashboard {
  myDrafts: ModerationBucket;
  needsReview: ModerationBucket;
  recentlyUpdated: ModerationBucket;
}
