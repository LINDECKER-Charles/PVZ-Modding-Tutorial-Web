import { TestBed } from '@angular/core/testing';
import { HttpClient, provideHttpClient, withInterceptors, withXhr } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';

import { SSR_API_ORIGIN, ssrApiOriginInterceptor } from './ssr-api-origin.interceptor';
import { environment } from '../../../environments/environment';

describe('ssrApiOriginInterceptor', () => {
  const internal = 'http://pvzf-modding-api:8080';

  const setup = (origin?: string | null) => {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(withXhr(), withInterceptors([ssrApiOriginInterceptor])),
        provideHttpClientTesting(),
        ...(origin === undefined ? [] : [{ provide: SSR_API_ORIGIN, useValue: origin }]),
      ],
    });
    return {
      http: TestBed.inject(HttpClient),
      httpMock: TestBed.inject(HttpTestingController),
    };
  };

  it("laisse les URLs intactes sans origine interne (navigateur)", () => {
    const { http, httpMock } = setup();
    http.get(`${environment.apiUrl}/api/topics`).subscribe();
    httpMock.expectOne(`${environment.apiUrl}/api/topics`).flush([]);
    httpMock.verify();
  });

  it("redirige les appels à l'API publique vers l'API interne pendant le SSR", () => {
    const { http, httpMock } = setup(internal);
    http.get(`${environment.apiUrl}/api/topics?lang=fr`).subscribe();
    httpMock.expectOne(`${internal}/api/topics?lang=fr`).flush([]);
    httpMock.verify();
  });

  it("ne touche ni les autres origines ni les chemins hors /api/", () => {
    const { http, httpMock } = setup(internal);
    http.get('https://example.com/api/topics').subscribe();
    http.get(`${environment.apiUrl}/uploads/users/1/avatar/a.webp`).subscribe();
    httpMock.expectOne('https://example.com/api/topics').flush([]);
    httpMock.expectOne(`${environment.apiUrl}/uploads/users/1/avatar/a.webp`).flush({});
    httpMock.verify();
  });
});
