import { LessonListItem } from '../../models/tutorial/tutorial.model';
import { LessonProgressState } from '../../models/tutorial/progress.model';
import {
  lessonGateState,
  publishedSequence,
  ProgressMap,
  resumeLesson,
  unlockedLessonIds,
} from './lesson-gating';

function lesson(id: number, status: LessonListItem['status'] = 'published'): LessonListItem {
  return { id, slug: `l${id}`, title: `L${id}`, order: id, status, language: 'en' };
}

function progress(entries: Array<[number, LessonProgressState]>): ProgressMap {
  return new Map(entries);
}

describe('lesson-gating', () => {
  describe('publishedSequence', () => {
    it('ne conserve que les lecons publiees, ordre preserve', () => {
      const seq = publishedSequence([lesson(1), lesson(2, 'draft'), lesson(3)]);
      expect(seq.map((l) => l.id)).toEqual([1, 3]);
    });

    it('liste vide -> tableau vide', () => {
      expect(publishedSequence([])).toEqual([]);
    });
  });

  describe('unlockedLessonIds', () => {
    it('le premier est toujours deverrouille', () => {
      const seq = [lesson(1), lesson(2), lesson(3)];
      const unlocked = unlockedLessonIds(seq, progress([]));
      expect([...unlocked]).toEqual([1]);
    });

    it('un done deverrouille le suivant', () => {
      const seq = [lesson(1), lesson(2), lesson(3)];
      const unlocked = unlockedLessonIds(seq, progress([[1, 'done']]));
      expect([...unlocked].sort()).toEqual([1, 2]);
    });

    it('chaine complete : tout deverrouille si tout done sauf dernier', () => {
      const seq = [lesson(1), lesson(2), lesson(3)];
      const unlocked = unlockedLessonIds(seq, progress([[1, 'done'], [2, 'done'], [3, 'done']]));
      expect([...unlocked].sort()).toEqual([1, 2, 3]);
    });

    it('un trou non-done re-verrouille le reste', () => {
      const seq = [lesson(1), lesson(2), lesson(3)];
      // 1 done -> 2 unlocked ; 2 pas done -> 3 reste verrouille
      const unlocked = unlockedLessonIds(seq, progress([[1, 'done']]));
      expect(unlocked.has(3)).toBeFalse();
    });
  });

  describe('resumeLesson', () => {
    it('renvoie la premiere lecon non terminee', () => {
      const seq = [lesson(1), lesson(2), lesson(3)];
      const r = resumeLesson(seq, progress([[1, 'done']]));
      expect(r?.id).toBe(2);
    });

    it('renvoie null si tout est done', () => {
      const seq = [lesson(1), lesson(2)];
      const r = resumeLesson(seq, progress([[1, 'done'], [2, 'done']]));
      expect(r).toBeNull();
    });
  });

  describe('lessonGateState', () => {
    const seq = [lesson(1), lesson(2), lesson(3)];

    it('done si progression done', () => {
      const p = progress([[1, 'done']]);
      const unlocked = unlockedLessonIds(seq, p);
      expect(lessonGateState(lesson(1), p, unlocked, 2)).toBe('done');
    });

    it('locked si non deverrouille', () => {
      const p = progress([]);
      const unlocked = unlockedLessonIds(seq, p);
      expect(lessonGateState(lesson(3), p, unlocked, 1)).toBe('locked');
    });

    it('current si deverrouille et = reprise', () => {
      const p = progress([]);
      const unlocked = unlockedLessonIds(seq, p);
      expect(lessonGateState(lesson(1), p, unlocked, 1)).toBe('current');
    });

    it('available si deverrouille, non termine, non courant', () => {
      const p = progress([[1, 'done']]);
      const unlocked = unlockedLessonIds(seq, p);
      // 2 est unlocked mais currentId pointe ailleurs
      expect(lessonGateState(lesson(2), p, unlocked, 99)).toBe('available');
    });
  });
});
