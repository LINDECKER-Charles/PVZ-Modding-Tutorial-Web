import { Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { AbstractRequestService } from '../abstract-request.service';
import { API } from '../api-endpoints';
import { ServiceResult } from '../../../models/user/friend.model';
import {
  CreateModuleRequest,
  ModuleDetail,
  ModuleListItem,
  ReorderRequest,
  ServiceResultData,
  TutorialQuery,
  UpdateModuleRequest,
} from '../../../models/tutorial/tutorial.model';

@Injectable({
  providedIn: 'root',
})
export class ModuleService extends AbstractRequestService {

  /** Cursus = modules ordonnés, filtrés par langue/statut. */
  public listCurriculum(query: TutorialQuery = {}): Observable<ModuleListItem[]> {
    return this.httpGet<ModuleListItem[]>(API.tutorialModules.base, {
      language: query.language || undefined,
      allLanguages: query.allLanguages ? 'true' : undefined,
      includeDrafts: query.includeDrafts ? 'true' : undefined,
    });
  }

  /** Modules publiés d'un auteur (toutes langues), pour le profil public. */
  public listByAuthor(authorSlug: string): Observable<ModuleListItem[]> {
    return this.httpGet<ModuleListItem[]>(
      API.tutorialModules.byAuthor(encodeURIComponent(authorSlug)),
    );
  }

  public getBySlug(slug: string, includeDrafts = false): Observable<ModuleDetail> {
    return this.httpGet<ModuleDetail>(
      API.tutorialModules.bySlug(encodeURIComponent(slug)),
      { includeDrafts: includeDrafts ? 'true' : undefined },
    );
  }

  public create(req: CreateModuleRequest): Observable<ServiceResultData<string>> {
    return this.httpPost<ServiceResultData<string>>(API.tutorialModules.base, req);
  }

  public update(id: number, req: UpdateModuleRequest): Observable<ServiceResult> {
    return this.httpPatch<ServiceResult>(API.tutorialModules.byId(id), req);
  }

  public reorder(orderedIds: number[]): Observable<ServiceResult> {
    const body: ReorderRequest = { orderedIds };
    return this.httpPost<ServiceResult>(API.tutorialModules.reorder, body);
  }

  public delete(id: number): Observable<ServiceResult> {
    return this.httpDelete<ServiceResult>(API.tutorialModules.byId(id));
  }

  /**
   * Duplique le module (copie Draft, même langue, leçons/blocs/médias inclus). MODDER+.
   * Le `data` renvoyé est le slug de la copie (cible de redirection vers l'édition).
   */
  public duplicateModule(id: number): Observable<ServiceResultData<string>> {
    return this.httpPost<ServiceResultData<string>>(API.tutorialModules.duplicate(id));
  }
}
