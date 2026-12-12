import { TestBed } from '@angular/core/testing';
import { HttpTestingController } from '@angular/common/http/testing';
import { PLATFORM_ID } from '@angular/core';

import { SecurityRequestService } from './security-request.service';
import { commonTestProviders } from '../../../../testing/test-setup';

describe('SecurityRequestService', () => {
  let service: SecurityRequestService;
  let httpMock: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [...commonTestProviders()],
    });
    service = TestBed.inject(SecurityRequestService);
    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => httpMock.verify());

  it('sendVerificationEmail POST /user/send-verify (authentifié)', () => {
    let result: { message: string } | undefined;
    service.sendVerificationEmail().subscribe((v) => (result = v));

    const req = httpMock.expectOne((r) => r.url.endsWith('/api/user/send-verify'));
    expect(req.request.method).toBe('POST');
    expect(req.request.withCredentials).toBeTrue();
    req.flush({ message: 'sent' });
    expect(result).toEqual({ message: 'sent' });
  });

  it('sendPasswordResetEmail POST l email dans le corps, jamais dans l URL', () => {
    service.sendPasswordResetEmail('a+test@b.com').subscribe();

    const req = httpMock.expectOne((r) => r.url.endsWith('/api/security/send-reset-password'));
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toEqual({ email: 'a+test@b.com' });
    req.flush({ message: 'ok' });
  });

  it('changePassword POST token + nouveau mot de passe', () => {
    service.changePassword('tok-123', 'NewPw!').subscribe();

    const req = httpMock.expectOne((r) => r.url.endsWith('/api/security/reset-password'));
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toEqual({ token: 'tok-123', newPassword: 'NewPw!' });
    req.flush({ message: 'ok' });
  });

  it('verifyEmail POST le token dans le corps, jamais dans l URL', () => {
    service.verifyEmail('tok/spe cial').subscribe();

    const req = httpMock.expectOne((r) => r.url.endsWith('/api/user/verify'));
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toEqual({ token: 'tok/spe cial' });
    req.flush({ message: 'verified' });
  });

  it('getEmailAvailability POST l email dans le corps', () => {
    let result: boolean | undefined;
    service.getEmailAvailability('a@b.com').subscribe((v) => (result = v));

    const req = httpMock.expectOne((r) => r.url.endsWith('/api/security/email-availability'));
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toEqual({ email: 'a@b.com' });
    req.flush(true);
    expect(result).toBeTrue();
  });
});

describe('SecurityRequestService (plateforme serveur)', () => {
  it('les endpoints publics SSR-safe n émettent aucune requête hors navigateur', () => {
    TestBed.configureTestingModule({
      providers: [...commonTestProviders(), { provide: PLATFORM_ID, useValue: 'server' }],
    });
    const service = TestBed.inject(SecurityRequestService);
    const httpMock = TestBed.inject(HttpTestingController);

    let emitted = false;
    service.sendPasswordResetEmail('a@b.com').subscribe(() => (emitted = true));

    httpMock.expectNone(() => true);
    expect(emitted).toBeFalse();
    httpMock.verify();
  });
});
