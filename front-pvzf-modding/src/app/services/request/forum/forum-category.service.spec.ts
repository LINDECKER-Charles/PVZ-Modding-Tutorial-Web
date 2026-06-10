import { TestBed } from '@angular/core/testing';
import { HttpTestingController } from '@angular/common/http/testing';

import { ForumCategoryService } from './forum-category.service';
import { commonTestProviders } from '../../../../testing/test-setup';

const BASE = 'http://localhost:5050/api';

describe('ForumCategoryService', () => {
  let service: ForumCategoryService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [...commonTestProviders()] });
    service = TestBed.inject(ForumCategoryService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('list : GET /forum-categories', () => {
    service.list().subscribe();
    const req = http.expectOne(`${BASE}/forum-categories`);
    expect(req.request.method).toBe('GET');
    req.flush([]);
  });

  it('listTags : GET /forum-categories/tags', () => {
    service.listTags().subscribe();
    const req = http.expectOne(`${BASE}/forum-categories/tags`);
    expect(req.request.method).toBe('GET');
    req.flush([]);
  });

  it('create : POST /forum-categories', () => {
    const body = { name: 'Bugs' } as never;
    service.create(body).subscribe();
    const req = http.expectOne(`${BASE}/forum-categories`);
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toEqual(body);
    req.flush({ success: true });
  });

  it('update : PATCH /forum-categories/:id', () => {
    const body = { name: 'Renamed' } as never;
    service.update(3, body).subscribe();
    const req = http.expectOne(`${BASE}/forum-categories/3`);
    expect(req.request.method).toBe('PATCH');
    expect(req.request.body).toEqual(body);
    req.flush({ success: true });
  });

  it('delete : DELETE /forum-categories/:id', () => {
    service.delete(9).subscribe();
    const req = http.expectOne(`${BASE}/forum-categories/9`);
    expect(req.request.method).toBe('DELETE');
    req.flush({ success: true });
  });
});
