import { Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { AbstractRequestService } from '../abstract-request.service';
import { API } from '../api-endpoints';
import { ServiceResult } from '../../../models/user/friend.model';
import { PagedResult } from '../../../models/interface/paged';
import {
  CommentDto,
  CommentSort,
  CreateCommentRequest,
  UpdateCommentRequest,
} from '../../../models/forum/forum.model';

@Injectable({
  providedIn: 'root',
})
export class CommentService extends AbstractRequestService {

  /**
   * Fils de commentaires racines paginés pour un topic.
   * `items` = commentaires racines de la page (chacun avec ses `replies`),
   * `total` = nombre total de fils racines. Défauts back : limit 20 / offset 0.
   *
   * `sort` (Top | Newest) est optionnel : tant que le back ne le prend pas en
   * charge, le paramètre est ignoré côté serveur et l'ordre reste celui par
   * défaut (l'UI de tri dégrade proprement sans casser le listing).
   */
  public listForTopic(
    topicId: number,
    limit = 20,
    offset = 0,
    sort?: CommentSort,
    fresh = false,
  ): Observable<PagedResult<CommentDto>> {
    const params: Record<string, string | number> = { limit, offset };
    if (sort) params['sort'] = sort;
    const path = API.topics.comments(topicId);
    // `fresh` : contourne le cache de transfert SSR (votes et réactions du lecteur).
    return fresh
      ? this.httpGetFresh<PagedResult<CommentDto>>(path, params)
      : this.httpGet<PagedResult<CommentDto>>(path, params);
  }

  public create(topicId: number, req: CreateCommentRequest): Observable<ServiceResult> {
    return this.httpPost<ServiceResult>(API.topics.comments(topicId), req);
  }

  public update(commentId: number, req: UpdateCommentRequest): Observable<ServiceResult> {
    return this.httpPatch<ServiceResult>(API.comments.byId(commentId), req);
  }

  public delete(commentId: number): Observable<ServiceResult> {
    return this.httpDelete<ServiceResult>(API.comments.byId(commentId));
  }
}
