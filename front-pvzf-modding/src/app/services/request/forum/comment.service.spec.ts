import { TestBed } from '@angular/core/testing';
import { HttpTestingController } from '@angular/common/http/testing';

import { CommentService } from './comment.service';
import { commonTestProviders } from '../../../../testing/test-setup';

const BASE = 'http://localhost:5050/api';

describe('CommentService', () => {
  let service: CommentService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [...commonTestProviders()] });
    service = TestBed.inject(CommentService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('listForTopic : GET avec limit/offset par defaut, sans sort', () => {
    service.listForTopic(42).subscribe();
    const req = http.expectOne((r) => r.url.split('?')[0] === `${BASE}/topics/42/comments`);
    expect(req.request.method).toBe('GET');
    expect(req.request.urlWithParams).toContain('limit=20');
    expect(req.request.urlWithParams).toContain('offset=0');
    expect(req.request.urlWithParams).not.toContain('sort=');
    req.flush({ items: [], total: 0 });
  });

  it('listForTopic fresh : contourne le cache de transfert SSR, paramètres conservés', () => {
    service.listForTopic(42, 20, 0, 'Top', true).subscribe();
    const req = http.expectOne((r) => r.url.split('?')[0] === `${BASE}/topics/42/comments`);
    expect(req.request.transferCache).toBeFalse();
    expect(req.request.withCredentials).toBeTrue();
    expect(req.request.urlWithParams).toContain('sort=Top');
    req.flush({ items: [], total: 0 });
  });

  it('listForTopic : sort propage quand fourni', () => {
    service.listForTopic(42, 10, 5, 'Top').subscribe();
    const req = http.expectOne((r) => r.url.split('?')[0] === `${BASE}/topics/42/comments`);
    expect(req.request.urlWithParams).toContain('limit=10');
    expect(req.request.urlWithParams).toContain('offset=5');
    expect(req.request.urlWithParams).toContain('sort=Top');
    req.flush({ items: [], total: 0 });
  });

  it('create : POST sur le topic', () => {
    service.create(7, { content: 'hello' } as never).subscribe();
    const req = http.expectOne(`${BASE}/topics/7/comments`);
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toEqual({ content: 'hello' });
    req.flush({});
  });

  it('update : PATCH sur le commentaire', () => {
    service.update(13, { content: 'edit' } as never).subscribe();
    const req = http.expectOne(`${BASE}/comments/13`);
    expect(req.request.method).toBe('PATCH');
    req.flush({});
  });

  it('delete : DELETE sur le commentaire', () => {
    service.delete(13).subscribe();
    const req = http.expectOne(`${BASE}/comments/13`);
    expect(req.request.method).toBe('DELETE');
    req.flush({});
  });
});
