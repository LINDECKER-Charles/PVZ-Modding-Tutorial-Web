import { Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { AbstractRequestService } from '../abstract-request.service';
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

  private readonly modulesUrl = `${this.baseUrl}/tutorial/modules`;

  /** Cursus = modules ordonnés, filtrés par langue/statut. */
  public listCurriculum(query: TutorialQuery = {}): Observable<ModuleListItem[]> {
    const params = new URLSearchParams();
    if (query.language) params.append('language', query.language);
    if (query.allLanguages) params.append('allLanguages', 'true');
    if (query.includeDrafts) params.append('includeDrafts', 'true');

    const qs = params.toString();
    const url = qs.length > 0 ? `${this.modulesUrl}?${qs}` : this.modulesUrl;

    return this.request<ModuleListItem[]>('GET', url);
  }

  public getBySlug(slug: string, includeDrafts = false): Observable<ModuleDetail> {
    const suffix = includeDrafts ? '?includeDrafts=true' : '';
    return this.request<ModuleDetail>('GET', `${this.modulesUrl}/${encodeURIComponent(slug)}${suffix}`);
  }

  public create(req: CreateModuleRequest): Observable<ServiceResultData<string>> {
    return this.request<ServiceResultData<string>>('POST', this.modulesUrl, req);
  }

  public update(id: number, req: UpdateModuleRequest): Observable<ServiceResult> {
    return this.request<ServiceResult>('PATCH', `${this.modulesUrl}/${id}`, req);
  }

  public reorder(orderedIds: number[]): Observable<ServiceResult> {
    const body: ReorderRequest = { orderedIds };
    return this.request<ServiceResult>('POST', `${this.modulesUrl}/reorder`, body);
  }

  public delete(id: number): Observable<ServiceResult> {
    return this.request<ServiceResult>('DELETE', `${this.modulesUrl}/${id}`);
  }

  /** Rattache ce module au groupe de traductions du module cible (MODDER+/auteur). */
  public linkTranslation(moduleId: number, targetSlug: string): Observable<ServiceResult> {
    return this.request<ServiceResult>(
      'POST',
      `${this.modulesUrl}/${moduleId}/translations/link`,
      { targetSlug },
    );
  }
}
