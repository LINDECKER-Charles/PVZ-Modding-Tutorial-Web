import { TestBed } from '@angular/core/testing';
import { provideHttpClient, withXhr } from '@angular/common/http';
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
        provideHttpClient(withXhr()),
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

  it("list n'ajoute pas mine/status par défaut (feed public inchangé)", () => {
    service.list({ limit: 10 }).subscribe();

    const req = httpMock.expectOne((r) => r.url.includes('/topics'));
    expect(req.request.url).not.toContain('mine=');
    expect(req.request.url).not.toContain('status=');
    expect(req.request.url).toContain('limit=10');
    req.flush({ items: [], total: 0, limit: 10, offset: 0 });
  });

  it('list pousse tous les filtres renseignés et ignore les chaînes vides', () => {
    service
      .list({
        limit: 5,
        offset: 10,
        type: 'question',
        category: 'aide',
        tag: 'bug',
        search: '  crash  ',
        author: 'bob',
        sort: 'Top',
        language: 'fr',
        hideResolved: true,
      })
      .subscribe();

    const req = httpMock.expectOne((r) => r.url.includes('/topics'));
    const url = req.request.url;
    expect(url).toContain('type=question');
    expect(url).toContain('category=aide');
    expect(url).toContain('tag=bug');
    expect(url).toContain('search=crash'); // trim appliqué
    expect(url).toContain('author=bob');
    expect(url).toContain('sort=Top');
    expect(url).toContain('language=fr');
    expect(url).toContain('hideResolved=true');
    expect(url).not.toContain('allLanguages');
    req.flush({ items: [], total: 0, limit: 5, offset: 10 });
  });

  it('list : allLanguages prime sur language et les filtres vides sont omis', () => {
    service.list({ allLanguages: true, language: 'fr', search: '   ' }).subscribe();

    const req = httpMock.expectOne((r) => r.url.includes('/topics'));
    expect(req.request.url).toContain('allLanguages=true');
    expect(req.request.url).not.toContain('language=fr');
    expect(req.request.url).not.toContain('search=');
    req.flush({ items: [], total: 0, limit: 20, offset: 0 });
  });

  it('getBySlug encode le slug', () => {
    service.getBySlug('sujet épicé').subscribe();

    const req = httpMock.expectOne((r) =>
      r.url.endsWith(`/topics/${encodeURIComponent('sujet épicé')}`),
    );
    expect(req.request.method).toBe('GET');
    expect(req.request.transferCache).toBeUndefined();
    req.flush({});
  });

  it('getBySlug fresh : contourne le cache de transfert SSR, session incluse', () => {
    service.getBySlug('mon-sujet', true).subscribe();

    const req = httpMock.expectOne((r) => r.url.endsWith('/topics/mon-sujet'));
    expect(req.request.method).toBe('GET');
    expect(req.request.transferCache).toBeFalse();
    expect(req.request.withCredentials).toBeTrue();
    req.flush({});
  });

  it('create POST le sujet', () => {
    const body = { title: 'T', content: 'C', type: 'question' } as never;
    service.create(body).subscribe();

    const req = httpMock.expectOne((r) => r.url.endsWith('/api/topics'));
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toBe(body);
    req.flush({ success: true, message: 'ok', data: 'slug' });
  });

  it('update PATCH topics/:id', () => {
    service.update(4, { title: 'Nouveau' } as never).subscribe();

    const req = httpMock.expectOne((r) => r.url.endsWith('/topics/4'));
    expect(req.request.method).toBe('PATCH');
    expect(req.request.body).toEqual({ title: 'Nouveau' });
    req.flush({ success: true, message: 'ok' });
  });

  it('delete DELETE topics/:id', () => {
    service.delete(4).subscribe();

    const req = httpMock.expectOne((r) => r.url.endsWith('/topics/4'));
    expect(req.request.method).toBe('DELETE');
    req.flush({ success: true, message: 'ok' });
  });

  it('publish POST topics/:id/publish', () => {
    service.publish(4).subscribe();

    const req = httpMock.expectOne((r) => r.url.endsWith('/topics/4/publish'));
    expect(req.request.method).toBe('POST');
    req.flush({ success: true, message: 'ok' });
  });

  it('pin et lock POST l état demandé', () => {
    service.pin(4, true).subscribe();
    const pinReq = httpMock.expectOne((r) => r.url.endsWith('/topics/4/pin'));
    expect(pinReq.request.body).toEqual({ pinned: true });
    pinReq.flush({ success: true, message: 'ok' });

    service.lock(4, false).subscribe();
    const lockReq = httpMock.expectOne((r) => r.url.endsWith('/topics/4/lock'));
    expect(lockReq.request.body).toEqual({ locked: false });
    lockReq.flush({ success: true, message: 'ok' });
  });

  it('vote POST la valeur et renvoie le score recalculé', () => {
    let result: unknown;
    service.vote(4, 1).subscribe((v) => (result = v));

    const req = httpMock.expectOne((r) => r.url.endsWith('/topics/4/vote'));
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toEqual({ value: 1 });
    req.flush({ success: true, message: 'ok', data: { score: 3, myVote: 1 } });
    expect(result).toEqual({ success: true, message: 'ok', data: { score: 3, myVote: 1 } });
  });

  it('acceptAnswer POST le commentaire accepté', () => {
    service.acceptAnswer(4, 99).subscribe();

    const req = httpMock.expectOne((r) => r.url.endsWith('/topics/4/accept-answer'));
    expect(req.request.body).toEqual({ commentId: 99 });
    req.flush({ success: true, message: 'ok' });
  });

  it('linkTranslation POST le slug cible', () => {
    service.linkTranslation(4, 'sujet-en').subscribe();

    const req = httpMock.expectOne((r) => r.url.endsWith('/topics/4/translations/link'));
    expect(req.request.body).toEqual({ targetSlug: 'sujet-en' });
    req.flush({ success: true, message: 'ok' });
  });

  it('toggleSave POST topics/:id/save', () => {
    service.toggleSave(4, true).subscribe();

    const req = httpMock.expectOne((r) => r.url.endsWith('/topics/4/save'));
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toEqual({ saved: true });
    req.flush({ success: true, message: 'ok', data: { isSaved: true } });
  });

  it('report POST le motif de signalement', () => {
    service.report(4, 'spam').subscribe();

    const req = httpMock.expectOne((r) => r.url.endsWith('/topics/4/report'));
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toEqual({ reason: 'spam' });
    req.flush({ success: true, message: 'ok' });
  });
});
