import { Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { AbstractRequestService } from '../abstract-request.service';
import { ServiceResult } from '../../../models/user/friend.model';
import {
  CreateLessonRequest,
  LessonDetail,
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
}
