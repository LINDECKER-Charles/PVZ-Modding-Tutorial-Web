import { HttpEventType } from '@angular/common/http';
import { Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { filter, map } from 'rxjs/operators';
import { AbstractRequestService } from '../abstract-request.service';
import { API } from '../api-endpoints';
import { environment } from '../../../../environments/environment';
import { ServiceResult } from '../../../models/user/friend.model';
import {
  CreateLessonRequest,
  LessonDetail,
  LessonVersionDetail,
  LessonVersionSummary,
  ReorderRequest,
  ServiceResultData,
  UpdateLessonRequest,
} from '../../../models/tutorial/tutorial.model';

/**
 * Réponse figée de `POST /api/tutorial/media`.
 * `url` = WebP pleine taille ; `srcset`/`width`/`height` = variantes Sharp (optionnels).
 */
export interface UploadedMedia {
  url: string;
  srcset?: string;
  width?: number;
  height?: number;
}

/** Événement de progression d'upload média tuto exposé au composant. */
export type MediaUploadEvent =
  | { kind: 'progress'; progress: number }
  | { kind: 'done'; result: UploadedMedia };

@Injectable({
  providedIn: 'root',
})
export class LessonService extends AbstractRequestService {

  public getBySlug(slug: string, includeDrafts = false): Observable<LessonDetail> {
    return this.httpGet<LessonDetail>(
      API.tutorialLessons.bySlug(encodeURIComponent(slug)),
      { includeDrafts: includeDrafts ? 'true' : undefined },
    );
  }

  public create(moduleId: number, req: CreateLessonRequest): Observable<ServiceResultData<string>> {
    return this.httpPost<ServiceResultData<string>>(API.tutorialModules.lessons(moduleId), req);
  }

  public update(id: number, req: UpdateLessonRequest): Observable<ServiceResult> {
    return this.httpPatch<ServiceResult>(API.tutorialLessons.byId(id), req);
  }

  public reorder(moduleId: number, orderedIds: number[]): Observable<ServiceResult> {
    const body: ReorderRequest = { orderedIds };
    return this.httpPost<ServiceResult>(API.tutorialModules.lessonsReorder(moduleId), body);
  }

  public delete(id: number): Observable<ServiceResult> {
    return this.httpDelete<ServiceResult>(API.tutorialLessons.byId(id));
  }

  /** Crée (ou récupère) le topic forum de discussion lié à la leçon ; renvoie son slug. */
  public startDiscussion(lessonId: number): Observable<{ slug: string }> {
    return this.httpPost<{ slug: string }>(API.tutorialLessons.discussion(lessonId));
  }

  /**
   * Upload d'un média de leçon (MODDER+) avec progression : émet des événements `progress` (0..100) puis un
   * unique `done`. Passe par `HttpClient` directement (`reportProgress`/`observe: 'events'`),
   * non couvert par les helpers d'`AbstractRequestService`. Mêmes en-têtes (`withCredentials`,
   * baseUrl `apiUrl/api`) que le reste des appels.
   */
  public uploadMediaWithProgress(file: File): Observable<MediaUploadEvent> {
    const url = `${environment.apiUrl}/api${API.tutorialLessons.media}`;
    const form = new FormData();
    form.append('file', file);
    return this.http
      .post<UploadedMedia>(url, form, {
        reportProgress: true,
        observe: 'events',
        withCredentials: true,
      })
      .pipe(
        map((event): MediaUploadEvent | null => {
          switch (event.type) {
            case HttpEventType.UploadProgress:
              return {
                kind: 'progress',
                progress: event.total ? Math.round((event.loaded / event.total) * 100) : 0,
              };
            case HttpEventType.Response:
              return { kind: 'done', result: event.body as UploadedMedia };
            default:
              return null;
          }
        }),
        filter((event): event is MediaUploadEvent => event !== null),
      );
  }

  /** Historique des versions (plus récente d'abord), MODDER+. */
  public getVersions(lessonId: number): Observable<LessonVersionSummary[]> {
    return this.httpGet<LessonVersionSummary[]>(API.tutorialLessons.versions(lessonId));
  }

  /** Instantané complet d'une version. */
  public getVersion(lessonId: number, versionNumber: number): Observable<LessonVersionDetail> {
    return this.httpGet<LessonVersionDetail>(
      API.tutorialLessons.version(lessonId, versionNumber),
    );
  }

  /** Restaure la leçon à l'état d'une version donnée. */
  public restoreVersion(lessonId: number, versionNumber: number): Observable<ServiceResult> {
    return this.httpPost<ServiceResult>(
      API.tutorialLessons.restoreVersion(lessonId, versionNumber),
    );
  }
}
