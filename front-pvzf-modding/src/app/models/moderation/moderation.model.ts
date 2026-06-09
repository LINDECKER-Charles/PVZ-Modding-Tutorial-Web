import { LessonListItem } from '../tutorial/tutorial.model';
import { TopicListItem } from '../forum/forum.model';
import { UserPreview } from '../user/friend.model';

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

// --- Feature 34 : file unifiée des signalements (MODÉRATEUR+) ---------------

/** Type de cible d'un signalement (discriminateur polymorphe côté back). */
export type ReportTargetType = 'topic' | 'comment' | 'message';

/** Cycle de vie d'un signalement. */
export type ReportStatus = 'open' | 'resolved' | 'rejected';

/**
 * Item de la file de modération (GET /api/admin/reports).
 *
 * `targetLink` est dépendant du type et permet une navigation directe vers la cible :
 *  - `topic`   -> slug du sujet ;
 *  - `comment` -> `{slugTopic}#comment-{id}` ;
 *  - `message` -> conversationId (string).
 */
export interface ReportItem {
  id: number;
  targetType: ReportTargetType;
  targetId: number;
  targetExcerpt: string | null;
  targetLink: string | null;
  reporter: UserPreview;
  reason: string;
  status: ReportStatus;
  createdAt: string;
  resolvedAt: string | null;
  resolvedBy: UserPreview | null;
}

/** Corps d'un signalement (motif obligatoire côté back, 5–1000 car.). */
export interface ReportRequest {
  reason?: string;
}

/** Corps d'une résolution/rejet de signalement (note de traitement optionnelle). */
export interface ResolveReportRequest {
  note?: string;
}
