import { Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { AbstractRequestService } from '../abstract-request.service';
import { API } from '../api-endpoints';
import { ServiceResult } from '../../../models/user/friend.model';
import { PagedResult } from '../../../models/interface/paged';
import {
  CommentDto,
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
   */
  public listForTopic(
    topicId: number,
    limit = 20,
    offset = 0,
  ): Observable<PagedResult<CommentDto>> {
    return this.httpGet<PagedResult<CommentDto>>(API.topics.comments(topicId), { limit, offset });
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
