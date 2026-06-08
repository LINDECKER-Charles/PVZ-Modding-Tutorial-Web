export type LessonProgressState = 'seen' | 'done';

export interface LessonProgress {
  lessonId: number;
  state: LessonProgressState;
}
