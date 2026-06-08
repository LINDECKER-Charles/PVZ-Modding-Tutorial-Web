import { Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { AbstractRequestService } from '../abstract-request.service';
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

@Injectable({
  providedIn: 'root',
})
export class LessonService extends AbstractRequestService {

  private readonly tutorialUrl = `${this.baseUrl}/tutorial`;

  public getBySlug(slug: string, includeDrafts = false): Observable<LessonDetail> {
    const suffix = includeDrafts ? '?includeDrafts=true' : '';
    return this.request<LessonDetail>('GET', `${this.tutorialUrl}/lessons/${encodeURIComponent(slug)}${suffix}`);
  }

  public create(moduleId: number, req: CreateLessonRequest): Observable<ServiceResultData<string>> {
    return this.request<ServiceResultData<string>>('POST', `${this.tutorialUrl}/modules/${moduleId}/lessons`, req);
  }

  public update(id: number, req: UpdateLessonRequest): Observable<ServiceResult> {
    return this.request<ServiceResult>('PATCH', `${this.tutorialUrl}/lessons/${id}`, req);
  }

  public reorder(moduleId: number, orderedIds: number[]): Observable<ServiceResult> {
    const body: ReorderRequest = { orderedIds };
    return this.request<ServiceResult>('POST', `${this.tutorialUrl}/modules/${moduleId}/lessons/reorder`, body);
  }

  public delete(id: number): Observable<ServiceResult> {
    return this.request<ServiceResult>('DELETE', `${this.tutorialUrl}/lessons/${id}`);
  }

  /** Crée (ou récupère) le topic forum de discussion lié à la leçon ; renvoie son slug. */
  public startDiscussion(lessonId: number): Observable<{ slug: string }> {
    return this.request<{ slug: string }>('POST', `${this.tutorialUrl}/lessons/${lessonId}/discussion`);
  }

  /**
   * Upload d'un média de leçon (MODDER+). Renvoie l'URL servable à stocker dans
   * un bloc image/gallery/compare. multipart, champ `file`.
   */
  public uploadMedia(file: File): Observable<{ url: string }> {
    const form = new FormData();
    form.append('file', file);
    return this.request<{ url: string }>('POST', `${this.tutorialUrl}/media`, form);
  }

  /** Rattache cette leçon au groupe de traductions de la leçon cible (MODDER+/auteur). */
  public linkTranslation(lessonId: number, targetSlug: string): Observable<ServiceResult> {
    return this.request<ServiceResult>(
      'POST',
      `${this.tutorialUrl}/lessons/${lessonId}/translations/link`,
      { targetSlug },
    );
  }

  /** Historique des versions (plus récente d'abord), MODDER+. */
  public getVersions(lessonId: number): Observable<LessonVersionSummary[]> {
    return this.request<LessonVersionSummary[]>('GET', `${this.tutorialUrl}/lessons/${lessonId}/versions`);
  }

  /** Instantané complet d'une version. */
  public getVersion(lessonId: number, versionNumber: number): Observable<LessonVersionDetail> {
    return this.request<LessonVersionDetail>(
      'GET',
      `${this.tutorialUrl}/lessons/${lessonId}/versions/${versionNumber}`,
    );
  }

  /** Restaure la leçon à l'état d'une version donnée. */
  public restoreVersion(lessonId: number, versionNumber: number): Observable<ServiceResult> {
    return this.request<ServiceResult>(
      'POST',
      `${this.tutorialUrl}/lessons/${lessonId}/versions/${versionNumber}/restore`,
    );
  }
}
