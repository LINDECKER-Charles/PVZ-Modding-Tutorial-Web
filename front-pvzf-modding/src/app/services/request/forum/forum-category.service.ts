import { Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { AbstractRequestService } from '../abstract-request.service';
import { API } from '../api-endpoints';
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

  public list(): Observable<CategoryDto[]> {
    return this.httpGet<CategoryDto[]>(API.forumCategories.base);
  }

  public listTags(): Observable<TagDto[]> {
    return this.httpGet<TagDto[]>(API.forumCategories.tags);
  }

  public create(req: CreateCategoryRequest): Observable<ServiceResult> {
    return this.httpPost<ServiceResult>(API.forumCategories.base, req);
  }

  public update(id: number, req: UpdateCategoryRequest): Observable<ServiceResult> {
    return this.httpPatch<ServiceResult>(API.forumCategories.byId(id), req);
  }

  public delete(id: number): Observable<ServiceResult> {
    return this.httpDelete<ServiceResult>(API.forumCategories.byId(id));
  }
}
