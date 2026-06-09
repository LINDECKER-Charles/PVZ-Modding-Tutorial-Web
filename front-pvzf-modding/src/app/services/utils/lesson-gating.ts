import { LessonListItem } from '../../models/tutorial/tutorial.model';
import { LessonProgressState } from '../../models/tutorial/progress.model';

/**
 * Etat d'affichage d'un mini-cours dans une sequence gatee.
 * Identique a la regle du curriculum (cf. CurriculumComponent) :
 *  - `done`      : progression === 'done' ;
 *  - `locked`    : le mini-cours precedent n'est pas `done` ;
 *  - `current`   : premier mini-cours non termine (= reprise) ;
 *  - `available` : deverrouille mais ni courant ni termine.
 */
export type LessonGateState = 'done' | 'current' | 'locked' | 'available';

/** Carte de progression indexee par lessonId (source ProgressService). */
export type ProgressMap = ReadonlyMap<number, LessonProgressState>;

/**
 * Sequence linearisee des mini-cours publies (filtre + ordre conserve).
 * Base du gating : la regle de verrouillage est « le precedent doit etre `done` ».
 */
export function publishedSequence(lessons: readonly LessonListItem[]): LessonListItem[] {
  return lessons.filter((l) => l.status === 'published');
}

/**
 * Set des ids deverrouilles : le premier de la sequence est toujours ouvert,
 * puis chaque mini-cours suivant un `done` l'est aussi.
 *
 * Extrait de la logique de gating du curriculum pour etre partage par la page
 * de detail module sans dependre du composant. Le curriculum garde sa propre
 * version (sequence cross-modules) ; ici la sequence est scopee a un module.
 */
export function unlockedLessonIds(
  sequence: readonly LessonListItem[],
  progress: ProgressMap,
): ReadonlySet<number> {
  const unlocked = new Set<number>();
  let prevDone = true; // le premier est toujours deverrouille
  for (const lesson of sequence) {
    if (prevDone) unlocked.add(lesson.id);
    prevDone = progress.get(lesson.id) === 'done';
  }
  return unlocked;
}

/** Premier mini-cours non termine dans l'ordre (= reprise), null si tout est fait. */
export function resumeLesson(
  sequence: readonly LessonListItem[],
  progress: ProgressMap,
): LessonListItem | null {
  return sequence.find((l) => progress.get(l.id) !== 'done') ?? null;
}

/**
 * Etat d'affichage d'un mini-cours donne, derive de la progression et du gating.
 * `currentId` est l'id de la reprise (cf. {@link resumeLesson}) pour le surlignage.
 */
export function lessonGateState(
  lesson: LessonListItem,
  progress: ProgressMap,
  unlocked: ReadonlySet<number>,
  currentId: number | null,
): LessonGateState {
  if (progress.get(lesson.id) === 'done') return 'done';
  if (!unlocked.has(lesson.id)) return 'locked';
  if (lesson.id === currentId) return 'current';
  return 'available';
}
