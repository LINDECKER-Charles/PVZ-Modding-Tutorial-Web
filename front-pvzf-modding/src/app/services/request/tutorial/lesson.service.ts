import { Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { AbstractRequestService } from '../abstract-request.service';
import { API } from '../api-endpoints';
import { ServiceResult } from '../../../models/user/friend.model';
import {
  ContentTranslation,
  CreatedLessonTranslation,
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
   * Upload d'un média de leçon (MODDER+). Renvoie l'URL servable à stocker dans
   * un bloc image/gallery/compare. multipart, champ `file`.
   */
  public uploadMedia(file: File): Observable<UploadedMedia> {
    const form = new FormData();
    form.append('file', file);
    return this.httpPost<UploadedMedia>(API.tutorialLessons.media, form);
  }

  /** Variantes du groupe de traductions de la leçon (brouillons inclus si auteur/MODDER). */
  public listTranslations(slug: string): Observable<ContentTranslation[]> {
    return this.httpGet<ContentTranslation[]>(
      API.tutorialLessons.translations(encodeURIComponent(slug)),
    );
  }

  /** Rattache cette leçon au groupe de traductions de la leçon cible (MODDER+/auteur). */
  public linkTranslation(lessonId: number, targetSlug: string): Observable<ServiceResult> {
    return this.httpPost<ServiceResult>(
      API.tutorialLessons.linkTranslation(lessonId),
      { targetSlug },
    );
  }

  /**
   * Duplique le mini-cours dans `targetLanguage` (PP-T3) : copie brouillon (blocs inclus),
   * même groupe de traduction. Renvoie le mini-cours créé (slug pour redirection).
   */
  public translate(lessonId: number, targetLanguage: string): Observable<ServiceResultData<CreatedLessonTranslation>> {
    return this.httpPost<ServiceResultData<CreatedLessonTranslation>>(
      API.tutorialLessons.translate(lessonId),
      { targetLanguage },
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
