import { HttpClient, HttpEventType } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { map } from 'rxjs/operators';

import { AbstractRequestService } from '../abstract-request.service';
import { API } from '../api-endpoints';
import { environment } from '../../../../environments/environment';

/**
 * Réponse JSON figée du endpoint d'upload forum.
 * `url` = WebP pleine taille ; `srcset`/`width`/`height` = variantes Sharp (optionnels).
 */
export interface UploadedImage {
  url: string;
  alt?: string;
  srcset?: string;
  width?: number;
  height?: number;
}

/** Événement de progression d'upload exposé au composant. */
export type UploadEvent =
  | { kind: 'progress'; progress: number }
  | { kind: 'done'; result: UploadedImage };

/**
 * Upload d'images du forum (questions / commentaires).
 *
 * `POST /api/forum/media`, multipart `{ file, alt? }`, réponse `{ url, alt? }`.
 * Calqué sur `LessonService.uploadMedia` ; ajoute une variante qui rapporte la
 * progression (`reportProgress`), non couverte par `AbstractRequestService`,
 * donc cette variante passe par `HttpClient` directement (mêmes en-têtes :
 * `withCredentials`, baseUrl `/api`).
 */
@Injectable({ providedIn: 'root' })
export class ForumMediaUploadService extends AbstractRequestService {
  private readonly httpClient = inject(HttpClient);

  /** Upload simple (sans progression). */
  public uploadImage(file: File, alt?: string): Observable<UploadedImage> {
    return this.httpPost<UploadedImage>(API.forumMedia, this.toFormData(file, alt));
  }

  /**
   * Upload avec progression : émet des événements `progress` (0..100) puis un
   * unique `done` portant le résultat. Bascule sur `HttpClient` car le helper
   * de base ne propage pas les `HttpEvent`.
   */
  public uploadImageWithProgress(file: File, alt?: string): Observable<UploadEvent> {
    const url = `${environment.apiUrl}/api${API.forumMedia}`;
    return this.httpClient
      .post<UploadedImage>(url, this.toFormData(file, alt), {
        reportProgress: true,
        observe: 'events',
        withCredentials: true,
      })
      .pipe(
        map((event): UploadEvent | null => {
          switch (event.type) {
            case HttpEventType.UploadProgress:
              return {
                kind: 'progress',
                progress: event.total ? Math.round((event.loaded / event.total) * 100) : 0,
              };
            case HttpEventType.Response:
              return { kind: 'done', result: event.body as UploadedImage };
            default:
              return null;
          }
        }),
        // On filtre les événements intermédiaires non pertinents.
        filterNonNull(),
      );
  }

  private toFormData(file: File, alt?: string): FormData {
    const form = new FormData();
    form.append('file', file);
    if (alt?.trim()) {
      form.append('alt', alt.trim());
    }
    return form;
  }
}

/** Opérateur local : ignore les `null` et resserre le type de sortie. */
function filterNonNull<T>() {
  return (source: Observable<T | null>): Observable<T> =>
    new Observable<T>((subscriber) =>
      source.subscribe({
        next: (value) => {
          if (value !== null) subscriber.next(value);
        },
        error: (err) => subscriber.error(err),
        complete: () => subscriber.complete(),
      }),
    );
}
