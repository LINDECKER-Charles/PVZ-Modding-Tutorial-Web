import { Injectable } from '@angular/core';
import { HttpParams } from '@angular/common/http';
import { Observable } from 'rxjs';
import { AbstractRequestService } from '../abstract-request.service';
import { API } from '../api-endpoints';
import { PagedResult } from '../../../models/interface/paged';
import { ServiceResult } from '../../../models/user/friend.model';
import {
  CreateTopicRequest,
  ServiceResultData,
  TopicDetail,
  TopicListItem,
  TopicQuery,
  UpdateTopicRequest,
  VoteResult,
  VoteValue,
} from '../../../models/forum/forum.model';

@Injectable({
  providedIn: 'root',
})
export class TopicService extends AbstractRequestService {

  public list(query: TopicQuery): Observable<PagedResult<TopicListItem>> {
    let params = new HttpParams();

    const append = (key: string, value: unknown): void => {
      if (value === null || value === undefined) return;
      const str = typeof value === 'string' ? value.trim() : String(value);
      if (str.length === 0) return;
      params = params.append(key, str);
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
    if (query.hideResolved) append('hideResolved', true);

    return this.httpGet<PagedResult<TopicListItem>>(API.topics.base, params);
  }

  /**
   * Brouillons de l'utilisateur courant (réservé à un appelant authentifié).
   * `language` permet de scoper le décompte/la liste à une langue de contenu.
   */
  public listMyDrafts(
    limit = 20,
    offset = 0,
    language?: Pick<TopicQuery, 'allLanguages' | 'language'>,
  ): Observable<PagedResult<TopicListItem>> {
    return this.list({ mine: true, status: 'draft', limit, offset, ...language });
  }

  /** `fresh` : contourne le cache de transfert SSR (vote, favori, réactions du lecteur). */
  public getBySlug(slug: string, fresh = false): Observable<TopicDetail> {
    const path = API.topics.bySlug(encodeURIComponent(slug));
    return fresh ? this.httpGetFresh<TopicDetail>(path) : this.httpGet<TopicDetail>(path);
  }

  public create(req: CreateTopicRequest): Observable<ServiceResultData<string>> {
    return this.httpPost<ServiceResultData<string>>(API.topics.base, req);
  }

  public update(id: number, req: UpdateTopicRequest): Observable<ServiceResult> {
    return this.httpPatch<ServiceResult>(API.topics.byId(id), req);
  }

  public delete(id: number): Observable<ServiceResult> {
    return this.httpDelete<ServiceResult>(API.topics.byId(id));
  }

  public publish(id: number): Observable<ServiceResult> {
    return this.httpPost<ServiceResult>(API.topics.publish(id));
  }

  public pin(id: number, pinned: boolean): Observable<ServiceResult> {
    return this.httpPost<ServiceResult>(API.topics.pin(id), { pinned });
  }

  public lock(id: number, locked: boolean): Observable<ServiceResult> {
    return this.httpPost<ServiceResult>(API.topics.lock(id), { locked });
  }

  /**
   * Vote sur un topic. Sémantique côté back : même valeur => annule le vote,
   * valeur opposée => bascule. Retourne le score recalculé et le vote courant.
   */
  public vote(topicId: number, value: VoteValue): Observable<ServiceResultData<VoteResult>> {
    return this.httpPost<ServiceResultData<VoteResult>>(API.topics.vote(topicId), { value });
  }

  public acceptAnswer(id: number, commentId: number): Observable<ServiceResult> {
    return this.httpPost<ServiceResult>(API.topics.acceptAnswer(id), { commentId });
  }

  /** Rattache ce topic au groupe de traductions du topic cible (MODDER+/auteur). */
  public linkTranslation(id: number, targetSlug: string): Observable<ServiceResult> {
    return this.httpPost<ServiceResult>(API.topics.linkTranslation(id), { targetSlug });
  }

  /**
   * Bascule l'état « enregistré » (bookmark/favori) du sujet pour l'appelant.
   * Endpoint toggle côté back : le corps est ignoré, l'état renvoyé (`data.isSaved`)
   * fait foi. Tant que le DTO n'expose pas `isSaved`, l'UI masque le bouton.
   */
  public toggleSave(id: number, saved: boolean): Observable<ServiceResultData<{ isSaved: boolean }>> {
    return this.httpPost<ServiceResultData<{ isSaved: boolean }>>(API.topics.save(id), { saved });
  }

  /**
   * Signale un sujet à la modération (alimente la file, cf. feature 05/26).
   */
  public report(id: number, reason: string): Observable<ServiceResult> {
    return this.httpPost<ServiceResult>(API.topics.report(id), { reason });
  }
}
