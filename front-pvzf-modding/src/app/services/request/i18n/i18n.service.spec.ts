import { TestBed } from '@angular/core/testing';
import { HttpTestingController } from '@angular/common/http/testing';

import { I18nService } from './i18n.service';
import { commonTestProviders } from '../../../../testing/test-setup';

const BASE = 'http://localhost:5050/api';

describe('I18nService', () => {
  let service: I18nService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [...commonTestProviders()] });
    service = TestBed.inject(I18nService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('getLanguages : GET /i18n/languages', () => {
    service.getLanguages().subscribe();
    const req = http.expectOne(`${BASE}/i18n/languages`);
    expect(req.request.method).toBe('GET');
    req.flush([]);
  });

  it('detect : GET /i18n/detect', () => {
    service.detect().subscribe();
    const req = http.expectOne(`${BASE}/i18n/detect`);
    expect(req.request.method).toBe('GET');
    req.flush({ language: 'fr' });
  });

  it('updateUserLanguage : PATCH /user/language', () => {
    service.updateUserLanguage('de').subscribe();
    const req = http.expectOne(`${BASE}/user/language`);
    expect(req.request.method).toBe('PATCH');
    expect(req.request.body).toEqual({ language: 'de' });
    req.flush({ message: 'ok', language: 'de' });
  });
});
