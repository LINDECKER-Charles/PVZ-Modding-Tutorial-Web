import { TestBed } from '@angular/core/testing';
import {
  HttpClient,
  HttpErrorResponse,
  provideHttpClient,
  withInterceptors,
  withXhr
} from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { Observable, Subject, of, throwError } from 'rxjs';

import { authInterceptor } from './auth-interceptor';
import { AuthService } from '../../services/request/auth.service';

describe('authInterceptor', () => {
  let http: HttpClient;
  let httpMock: HttpTestingController;
  let auth: jasmine.SpyObj<Pick<AuthService, 'refresh'>>;

  beforeEach(() => {
    auth = jasmine.createSpyObj<Pick<AuthService, 'refresh'>>('AuthService', ['refresh']);

    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(withXhr(), withInterceptors([authInterceptor])),
        provideHttpClientTesting(),
        { provide: AuthService, useValue: auth },
      ],
    });

    http = TestBed.inject(HttpClient);
    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => httpMock.verify());

  it('ajoute withCredentials et laisse passer les réponses OK', () => {
    let result: unknown;
    http.get('/api/data').subscribe((v) => (result = v));

    const req = httpMock.expectOne('/api/data');
    expect(req.request.withCredentials).toBeTrue();
    req.flush({ ok: true });

    expect(result).toEqual({ ok: true });
    expect(auth.refresh).not.toHaveBeenCalled();
  });

  it('propage les erreurs non-401 sans tenter de refresh', () => {
    let error: HttpErrorResponse | undefined;
    http.get('/api/data').subscribe({ error: (e) => (error = e) });

    httpMock.expectOne('/api/data').flush(null, { status: 500, statusText: 'Server Error' });

    expect(error?.status).toBe(500);
    expect(auth.refresh).not.toHaveBeenCalled();
  });

  for (const url of ['/api/auth/refresh', '/api/auth/login', '/api/auth/register']) {
    it(`propage le 401 de ${url} sans déclencher de refresh`, () => {
      let error: HttpErrorResponse | undefined;
      http.post(url, {}).subscribe({ error: (e) => (error = e) });

      httpMock.expectOne(url).flush(null, { status: 401, statusText: 'Unauthorized' });

      expect(error?.status).toBe(401);
      expect(auth.refresh).not.toHaveBeenCalled();
    });
  }

  it('401 + refresh OK : rejoue la requête initiale', () => {
    auth.refresh.and.returnValue(of(true));

    let result: unknown;
    http.get('/api/secure').subscribe((v) => (result = v));

    httpMock.expectOne('/api/secure').flush(null, { status: 401, statusText: 'Unauthorized' });

    const retry = httpMock.expectOne('/api/secure');
    expect(retry.request.withCredentials).toBeTrue();
    retry.flush({ data: 42 });

    expect(result).toEqual({ data: 42 });
    expect(auth.refresh).toHaveBeenCalledTimes(1);
  });

  it('401 + refresh KO (false) : propage le 401 initial sans rejouer', () => {
    auth.refresh.and.returnValue(of(false));

    let error: HttpErrorResponse | undefined;
    http.get('/api/secure').subscribe({ error: (e) => (error = e) });

    httpMock.expectOne('/api/secure').flush(null, { status: 401, statusText: 'Unauthorized' });

    httpMock.expectNone('/api/secure');
    expect(error?.status).toBe(401);
  });

  it('401 + refresh en erreur : propage l erreur du refresh et réarme l état', () => {
    auth.refresh.and.returnValue(throwError(() => new Error('refresh KO')));

    let error: unknown;
    http.get('/api/secure').subscribe({ error: (e) => (error = e) });
    httpMock.expectOne('/api/secure').flush(null, { status: 401, statusText: 'Unauthorized' });

    expect((error as Error).message).toBe('refresh KO');

    // isRefreshing doit être retombé : un nouveau 401 relance un refresh.
    auth.refresh.and.returnValue(of(true));
    let result: unknown;
    http.get('/api/secure').subscribe((v) => (result = v));
    httpMock.expectOne('/api/secure').flush(null, { status: 401, statusText: 'Unauthorized' });
    httpMock.expectOne('/api/secure').flush({ ok: true });

    expect(result).toEqual({ ok: true });
    expect(auth.refresh).toHaveBeenCalledTimes(2);
  });

  it('401 concurrents : un seul refresh, les deux requêtes rejouées', () => {
    const refresh$ = new Subject<boolean>();
    auth.refresh.and.returnValue(refresh$ as unknown as Observable<boolean>);

    let resultA: unknown;
    let resultB: unknown;
    http.get('/api/a').subscribe((v) => (resultA = v));
    http.get('/api/b').subscribe((v) => (resultB = v));

    // A déclenche le refresh ; B (401 pendant le refresh) se met en attente.
    httpMock.expectOne('/api/a').flush(null, { status: 401, statusText: 'Unauthorized' });
    httpMock.expectOne('/api/b').flush(null, { status: 401, statusText: 'Unauthorized' });
    expect(auth.refresh).toHaveBeenCalledTimes(1);

    refresh$.next(true);
    refresh$.complete();

    httpMock.expectOne('/api/a').flush({ id: 'a' });
    httpMock.expectOne('/api/b').flush({ id: 'b' });

    expect(resultA).toEqual({ id: 'a' });
    expect(resultB).toEqual({ id: 'b' });
  });

  it('401 concurrents + refresh KO : les deux requêtes reçoivent leur 401', () => {
    const refresh$ = new Subject<boolean>();
    auth.refresh.and.returnValue(refresh$ as unknown as Observable<boolean>);

    let errorA: HttpErrorResponse | undefined;
    let errorB: HttpErrorResponse | undefined;
    http.get('/api/a').subscribe({ error: (e) => (errorA = e) });
    http.get('/api/b').subscribe({ error: (e) => (errorB = e) });

    httpMock.expectOne('/api/a').flush(null, { status: 401, statusText: 'Unauthorized' });
    httpMock.expectOne('/api/b').flush(null, { status: 401, statusText: 'Unauthorized' });

    refresh$.next(false);
    refresh$.complete();

    expect(errorA?.status).toBe(401);
    expect(errorB?.status).toBe(401);
    expect(auth.refresh).toHaveBeenCalledTimes(1);
  });
});
