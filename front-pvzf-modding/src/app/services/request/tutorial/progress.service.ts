import { Injectable, computed, signal } from '@angular/core';
import { Observable, catchError, of, tap } from 'rxjs';
import { AbstractRequestService } from '../abstract-request.service';
import { LessonProgress, LessonProgressState } from '../../../models/tutorial/progress.model';

/**
 * Progression Argent -> Or des mini-cours.
 *
 * Cache en mémoire indexé par moduleSlug (clé `*` = cursus complet). Tout 401
 * (utilisateur anonyme) est neutralisé en progression vide : la lecture reste
 * possible, l'UI affiche simplement 0 % et invite à se connecter.
 */
@Injectable({ providedIn: 'root' })
export class ProgressService extends AbstractRequestService {

  private static readonly ALL = '*';
  private readonly tutorialUrl = `${this.baseUrl}/tutorial`;

  /** État indexé par lessonId, source de vérité de l'UI. */
  private readonly stateById = signal<ReadonlyMap<number, LessonProgressState>>(new Map());

  /** Vue immuable consommée par les composants (recalcule sur set). */
  public readonly progress = computed(() => this.stateById());

  /** Charge la progression (cursus ou module) et hydrate le cache. */
  public getProgress(moduleSlug?: string): Observable<LessonProgress[]> {
    const params = moduleSlug ? `?moduleSlug=${encodeURIComponent(moduleSlug)}` : '';

    return this.request<LessonProgress[]>('GET', `${this.tutorialUrl}/progress${params}`).pipe(
      tap((rows) => this.mergeRows(rows ?? [])),
      catchError(() => {
        // 401 anonyme / réseau : progression vide, pas de crash.
        if (!moduleSlug) this.stateById.set(new Map());
        return of<LessonProgress[]>([]);
      }),
    );
  }

  /** Upsert d'un état de leçon ; met à jour le cache de façon optimiste au succès. */
  public setProgress(lessonId: number, state: LessonProgressState): Observable<LessonProgress> {
    return this.request<LessonProgress>(
      'POST',
      `${this.tutorialUrl}/lessons/${lessonId}/progress`,
      { state },
    ).pipe(
      tap(() => this.patch(lessonId, state)),
    );
  }

  /** État courant d'une leçon (undefined si jamais touchée). */
  public stateOf(lessonId: number): LessonProgressState | undefined {
    return this.stateById().get(lessonId);
  }

  public isDone(lessonId: number): boolean {
    return this.stateById().get(lessonId) === 'done';
  }

  public reset(): void {
    this.stateById.set(new Map());
  }

  private mergeRows(rows: LessonProgress[]): void {
    const next = new Map(this.stateById());
    for (const row of rows) next.set(row.lessonId, row.state);
    this.stateById.set(next);
  }

  private patch(lessonId: number, state: LessonProgressState): void {
    const next = new Map(this.stateById());
    next.set(lessonId, state);
    this.stateById.set(next);
  }
}
