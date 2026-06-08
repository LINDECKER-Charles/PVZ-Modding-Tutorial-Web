import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { provideRouter } from '@angular/router';

import { TopicService } from './topic.service';
import { AuthService } from '../auth.service';

describe('TopicService', () => {
  let service: TopicService;
  let httpMock: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        { provide: AuthService, useValue: {} },
      ],
    });

    service = TestBed.inject(TopicService);
    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => httpMock.verify());

  it('listMyDrafts cible mine=true & status=draft', () => {
    service.listMyDrafts().subscribe();

    const req = httpMock.expectOne((r) => r.url.includes('/topics'));
    expect(req.request.method).toBe('GET');
    expect(req.request.url).toContain('mine=true');
    expect(req.request.url).toContain('status=draft');
    req.flush({ items: [], total: 0, limit: 20, offset: 0 });
  });

  it('list n’ajoute pas mine/status par défaut (feed public inchangé)', () => {
    service.list({ limit: 10 }).subscribe();

    const req = httpMock.expectOne((r) => r.url.includes('/topics'));
    expect(req.request.url).not.toContain('mine=');
    expect(req.request.url).not.toContain('status=');
    expect(req.request.url).toContain('limit=10');
    req.flush({ items: [], total: 0, limit: 10, offset: 0 });
  });
});
