import { Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { AbstractRequestService } from '../abstract-request.service';
import { PagedResult } from '../../../models/interface/paged';
import { ServiceResult } from '../../../models/user/friend.model';
import {
  CreateTopicRequest,
  ServiceResultData,
  TopicDetail,
  TopicListItem,
  TopicQuery,
  UpdateTopicRequest,
} from '../../../models/forum/forum.model';

@Injectable({
  providedIn: 'root',
})
export class TopicService extends AbstractRequestService {

  private readonly topicsUrl = `${this.baseUrl}/topics`;

  public list(query: TopicQuery): Observable<PagedResult<TopicListItem>> {
    const params = new URLSearchParams();

    const append = (key: string, value: unknown): void => {
      if (value === null || value === undefined) return;
      const str = typeof value === 'string' ? value.trim() : String(value);
      if (str.length === 0) return;
      params.append(key, str);
    };

    append('limit', query.limit);
    append('offset', query.offset);
    append('type', query.type);
    append('category', query.category);
    append('tag', query.tag);
    append('search', query.search);
    append('author', query.author);
    append('sort', query.sort);
    if (query.mine) append('mine', true);
    append('status', query.status);
    if (query.allLanguages) append('allLanguages', true);
    else append('language', query.language);

    const qs = params.toString();
    const url = qs.length > 0 ? `${this.topicsUrl}?${qs}` : this.topicsUrl;

    return this.request<PagedResult<TopicListItem>>('GET', url);
  }

  /** Brouillons de l'utilisateur courant (réservé à un appelant authentifié). */
  public listMyDrafts(limit = 20, offset = 0): Observable<PagedResult<TopicListItem>> {
    return this.list({ mine: true, status: 'draft', limit, offset });
  }

  public getBySlug(slug: string): Observable<TopicDetail> {
    return this.request<TopicDetail>('GET', `${this.topicsUrl}/${encodeURIComponent(slug)}`);
  }

  public create(req: CreateTopicRequest): Observable<ServiceResultData<string>> {
    return this.request<ServiceResultData<string>>('POST', this.topicsUrl, req);
  }

  public update(id: number, req: UpdateTopicRequest): Observable<ServiceResult> {
    return this.request<ServiceResult>('PATCH', `${this.topicsUrl}/${id}`, req);
  }

  public delete(id: number): Observable<ServiceResult> {
    return this.request<ServiceResult>('DELETE', `${this.topicsUrl}/${id}`);
  }

  public publish(id: number): Observable<ServiceResult> {
    return this.request<ServiceResult>('POST', `${this.topicsUrl}/${id}/publish`);
  }

  public pin(id: number, pinned: boolean): Observable<ServiceResult> {
    return this.request<ServiceResult>('POST', `${this.topicsUrl}/${id}/pin`, { pinned });
  }

  public lock(id: number, locked: boolean): Observable<ServiceResult> {
    return this.request<ServiceResult>('POST', `${this.topicsUrl}/${id}/lock`, { locked });
  }

  public acceptAnswer(id: number, commentId: number): Observable<ServiceResult> {
    return this.request<ServiceResult>('POST', `${this.topicsUrl}/${id}/accept-answer`, { commentId });
  }

  /** Rattache ce topic au groupe de traductions du topic cible (MODDER+/auteur). */
  public linkTranslation(id: number, targetSlug: string): Observable<ServiceResult> {
    return this.request<ServiceResult>('POST', `${this.topicsUrl}/${id}/translations/link`, { targetSlug });
  }
}
