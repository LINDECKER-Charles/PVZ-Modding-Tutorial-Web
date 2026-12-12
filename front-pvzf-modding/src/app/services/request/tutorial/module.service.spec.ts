import { TestBed } from '@angular/core/testing';
import { provideHttpClient, withXhr } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { provideRouter } from '@angular/router';

import { ModuleService } from './module.service';
import { AuthService } from '../auth.service';

describe('ModuleService', () => {
  let service: ModuleService;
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

    service = TestBed.inject(ModuleService);
    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => httpMock.verify());

  it('listCurriculum sans filtre ne pousse aucun query param', () => {
    service.listCurriculum().subscribe();

    const req = httpMock.expectOne((r) => r.url.includes('/tutorial/modules'));
    expect(req.request.method).toBe('GET');
    expect(req.request.url).not.toContain('?');
    req.flush([]);
  });

  it('listCurriculum applique language', () => {
    service.listCurriculum({ language: 'fr' }).subscribe();

    const req = httpMock.expectOne((r) => r.url.includes('/tutorial/modules'));
    expect(req.request.url).toContain('language=fr');
    expect(req.request.url).not.toContain('allLanguages');
    req.flush([]);
  });

  it('listCurriculum allLanguages + includeDrafts', () => {
    service.listCurriculum({ allLanguages: true, includeDrafts: true }).subscribe();

    const req = httpMock.expectOne((r) => r.url.includes('/tutorial/modules'));
    expect(req.request.url).toContain('allLanguages=true');
    expect(req.request.url).toContain('includeDrafts=true');
    req.flush([]);
  });

  it('getBySlug encode le slug et ajoute includeDrafts', () => {
    service.getBySlug('prise en main', true).subscribe();

    const req = httpMock.expectOne((r) => r.url.includes('/tutorial/modules/'));
    expect(req.request.method).toBe('GET');
    expect(req.request.urlWithParams).toContain('prise%20en%20main');
    expect(req.request.urlWithParams).toContain('includeDrafts=true');
    req.flush({});
  });

  it('create POST sur la collection', () => {
    service.create({ title: 'Module', publish: true }).subscribe();

    const req = httpMock.expectOne((r) => r.url.endsWith('/tutorial/modules'));
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toEqual({ title: 'Module', publish: true });
    req.flush({ success: true, message: 'ok', data: 'module' });
  });

  it('update PATCH avec id', () => {
    service.update(7, { status: 'published' }).subscribe();

    const req = httpMock.expectOne((r) => r.url.endsWith('/tutorial/modules/7'));
    expect(req.request.method).toBe('PATCH');
    expect(req.request.body).toEqual({ status: 'published' });
    req.flush({ success: true, message: 'ok' });
  });

  it('reorder POST /reorder avec orderedIds', () => {
    service.reorder([3, 1, 2]).subscribe();

    const req = httpMock.expectOne((r) => r.url.endsWith('/tutorial/modules/reorder'));
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toEqual({ orderedIds: [3, 1, 2] });
    req.flush({ success: true, message: 'ok' });
  });

  it('delete DELETE avec id', () => {
    service.delete(9).subscribe();

    const req = httpMock.expectOne((r) => r.url.endsWith('/tutorial/modules/9'));
    expect(req.request.method).toBe('DELETE');
    req.flush({ success: true, message: 'ok' });
  });
});
