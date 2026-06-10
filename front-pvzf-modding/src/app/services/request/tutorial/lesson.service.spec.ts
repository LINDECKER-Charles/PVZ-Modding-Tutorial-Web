import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { provideRouter } from '@angular/router';

import { LessonService } from './lesson.service';
import { AuthService } from '../auth.service';

describe('LessonService', () => {
  let service: LessonService;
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

    service = TestBed.inject(LessonService);
    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => httpMock.verify());

  it('getBySlug sans drafts ne pousse pas includeDrafts', () => {
    service.getBySlug('installer-env').subscribe();

    const req = httpMock.expectOne((r) => r.url.includes('/tutorial/lessons/'));
    expect(req.request.method).toBe('GET');
    expect(req.request.urlWithParams).not.toContain('includeDrafts');
    req.flush({});
  });

  it('getBySlug avec drafts ajoute includeDrafts', () => {
    service.getBySlug('installer-env', true).subscribe();

    const req = httpMock.expectOne((r) => r.url.includes('/tutorial/lessons/'));
    expect(req.request.urlWithParams).toContain('includeDrafts=true');
    req.flush({});
  });

  it('create POST niché sous le module', () => {
    const blocks = [{ order: 0, type: 'markdown' as const, markdown: 'x' }];
    service.create(5, { title: 'Cours', blocks, publish: false }).subscribe();

    const req = httpMock.expectOne((r) => r.url.endsWith('/tutorial/modules/5/lessons'));
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toEqual({ title: 'Cours', blocks, publish: false });
    req.flush({ success: true, message: 'ok', data: 'cours' });
  });

  it('update PATCH sur lessons/:id', () => {
    service.update(8, { status: 'published' }).subscribe();

    const req = httpMock.expectOne((r) => r.url.endsWith('/tutorial/lessons/8'));
    expect(req.request.method).toBe('PATCH');
    expect(req.request.body).toEqual({ status: 'published' });
    req.flush({ success: true, message: 'ok' });
  });

  it('reorder POST niché sous le module', () => {
    service.reorder(5, [2, 1]).subscribe();

    const req = httpMock.expectOne((r) => r.url.endsWith('/tutorial/modules/5/lessons/reorder'));
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toEqual({ orderedIds: [2, 1] });
    req.flush({ success: true, message: 'ok' });
  });

  it('delete DELETE sur lessons/:id', () => {
    service.delete(8).subscribe();

    const req = httpMock.expectOne((r) => r.url.endsWith('/tutorial/lessons/8'));
    expect(req.request.method).toBe('DELETE');
    req.flush({ success: true, message: 'ok' });
  });

  it('getBySlug encode le slug', () => {
    service.getBySlug('cours épicé').subscribe();

    const req = httpMock.expectOne((r) =>
      r.url.endsWith(`/tutorial/lessons/${encodeURIComponent('cours épicé')}`),
    );
    expect(req.request.method).toBe('GET');
    req.flush({});
  });

  it('startDiscussion POST sur lessons/:id/discussion', () => {
    let result: { slug: string } | undefined;
    service.startDiscussion(8).subscribe((v) => (result = v));

    const req = httpMock.expectOne((r) => r.url.endsWith('/tutorial/lessons/8/discussion'));
    expect(req.request.method).toBe('POST');
    req.flush({ slug: 'discussion-cours' });
    expect(result).toEqual({ slug: 'discussion-cours' });
  });

  it('uploadMedia POST multipart avec le fichier', () => {
    const file = new File(['x'], 'capture.png', { type: 'image/png' });
    let result: { url: string } | undefined;
    service.uploadMedia(file).subscribe((v) => (result = v));

    const req = httpMock.expectOne((r) => r.url.endsWith('/tutorial/media'));
    expect(req.request.method).toBe('POST');
    expect(req.request.body instanceof FormData).toBeTrue();
    expect((req.request.body as FormData).get('file')).toBe(file);
    req.flush({ url: '/uploads/capture.webp' });
    expect(result?.url).toBe('/uploads/capture.webp');
  });

  it('listTranslations GET avec slug encodé', () => {
    service.listTranslations('cours fr').subscribe();

    const req = httpMock.expectOne((r) =>
      r.url.endsWith('/tutorial/lessons/cours%20fr/translations'),
    );
    expect(req.request.method).toBe('GET');
    req.flush([]);
  });

  it('linkTranslation POST le slug cible', () => {
    service.linkTranslation(8, 'cours-en').subscribe();

    const req = httpMock.expectOne((r) => r.url.endsWith('/tutorial/lessons/8/translations/link'));
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toEqual({ targetSlug: 'cours-en' });
    req.flush({ success: true, message: 'ok' });
  });

  it('translate POST la langue cible', () => {
    service.translate(8, 'en').subscribe();

    const req = httpMock.expectOne((r) => r.url.endsWith('/tutorial/lessons/8/translations'));
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toEqual({ targetLanguage: 'en' });
    req.flush({ success: true, message: 'ok', data: { slug: 'cours-en' } });
  });

  it('getVersions GET l historique', () => {
    service.getVersions(8).subscribe();

    const req = httpMock.expectOne((r) => r.url.endsWith('/tutorial/lessons/8/versions'));
    expect(req.request.method).toBe('GET');
    req.flush([]);
  });

  it('getVersion GET un instantané précis', () => {
    service.getVersion(8, 3).subscribe();

    const req = httpMock.expectOne((r) => r.url.endsWith('/tutorial/lessons/8/versions/3'));
    expect(req.request.method).toBe('GET');
    req.flush({});
  });

  it('restoreVersion POST la restauration', () => {
    service.restoreVersion(8, 3).subscribe();

    const req = httpMock.expectOne((r) =>
      r.url.endsWith('/tutorial/lessons/8/versions/3/restore'),
    );
    expect(req.request.method).toBe('POST');
    req.flush({ success: true, message: 'ok' });
  });
});
