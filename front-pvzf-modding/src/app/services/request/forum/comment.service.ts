import { Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { AbstractRequestService } from '../abstract-request.service';
import { ServiceResult } from '../../../models/user/friend.model';
import {
  CommentDto,
  CreateCommentRequest,
  UpdateCommentRequest,
} from '../../../models/forum/forum.model';

@Injectable({
  providedIn: 'root',
})
export class CommentService extends AbstractRequestService {

  public listForTopic(topicId: number): Observable<CommentDto[]> {
    return this.request<CommentDto[]>('GET', `${this.baseUrl}/topics/${topicId}/comments`);
  }

  public create(topicId: number, req: CreateCommentRequest): Observable<ServiceResult> {
    return this.request<ServiceResult>('POST', `${this.baseUrl}/topics/${topicId}/comments`, req);
  }

  public update(commentId: number, req: UpdateCommentRequest): Observable<ServiceResult> {
    return this.request<ServiceResult>('PATCH', `${this.baseUrl}/comments/${commentId}`, req);
  }

  public delete(commentId: number): Observable<ServiceResult> {
    return this.request<ServiceResult>('DELETE', `${this.baseUrl}/comments/${commentId}`);
  }
}
