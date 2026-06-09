import { Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { AbstractRequestService } from '../abstract-request.service';
import { API } from '../api-endpoints';
import { ServiceResult } from '../../../models/user/friend.model';
import {
  ContentTranslation,
  CreatedTranslation,
  CreateModuleRequest,
  ModuleDetail,
  ModuleListItem,
  ModuleTranslationCandidate,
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

  /** Rattache ce module au groupe de traductions du module cible (MODDER+/auteur). */
  public linkTranslation(moduleId: number, targetSlug: string): Observable<ServiceResult> {
    return this.httpPost<ServiceResult>(
      API.tutorialModules.linkTranslation(moduleId),
      { targetSlug },
    );
  }

  /**
   * Amorce un brouillon de traduction du module dans `language` (titre/résumé copiés
   * du source, même TranslationGroupId, leçons non clonées). MODDER+/auteur.
   * Le `data` renvoyé contient le slug du brouillon créé (cible de navigation).
   */
  public createTranslation(
    moduleId: number,
    language: string,
  ): Observable<ServiceResultData<CreatedTranslation>> {
    return this.httpPost<ServiceResultData<CreatedTranslation>>(
      API.tutorialModules.createTranslation(moduleId),
      { language },
    );
  }

  /** Variantes du groupe de traductions du module (brouillons inclus si auteur/MODDER). */
  public listTranslations(slug: string): Observable<ContentTranslation[]> {
    return this.httpGet<ContentTranslation[]>(
      API.tutorialModules.translations(encodeURIComponent(slug)),
    );
  }

  /**
   * Modules candidats à lier comme traduction du module source : filtrés sur la
   * langue cible, hors groupe de traductions courant, recherche par titre.
   * Liste simple (non paginée). MODDER+/auteur.
   */
  public searchModulesForTranslation(
    sourceModuleId: number,
    language: string,
    search: string,
  ): Observable<ModuleTranslationCandidate[]> {
    return this.httpGet<ModuleTranslationCandidate[]>(
      API.tutorialModules.searchForTranslation,
      { sourceModuleId, language, search: search.trim() || undefined },
    );
  }
}
