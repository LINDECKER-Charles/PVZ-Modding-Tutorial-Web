import { Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { AbstractRequestService } from '../abstract-request.service';
import { ServiceResult } from '../../../models/user/friend.model';
import {
  CategoryDto,
  CreateCategoryRequest,
  TagDto,
  UpdateCategoryRequest,
} from '../../../models/forum/forum.model';

@Injectable({
  providedIn: 'root',
})
export class ForumCategoryService extends AbstractRequestService {

  private readonly categoriesUrl = `${this.baseUrl}/forum-categories`;

  public list(): Observable<CategoryDto[]> {
    return this.request<CategoryDto[]>('GET', this.categoriesUrl);
  }

  public listTags(): Observable<TagDto[]> {
    return this.request<TagDto[]>('GET', `${this.categoriesUrl}/tags`);
  }

  public create(req: CreateCategoryRequest): Observable<ServiceResult> {
    return this.request<ServiceResult>('POST', this.categoriesUrl, req);
  }

  public update(id: number, req: UpdateCategoryRequest): Observable<ServiceResult> {
    return this.request<ServiceResult>('PATCH', `${this.categoriesUrl}/${id}`, req);
  }

  public delete(id: number): Observable<ServiceResult> {
    return this.request<ServiceResult>('DELETE', `${this.categoriesUrl}/${id}`);
  }
}
