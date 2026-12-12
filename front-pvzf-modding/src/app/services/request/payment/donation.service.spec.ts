import { TestBed } from '@angular/core/testing';
import { HttpTestingController } from '@angular/common/http/testing';

import { DonationService } from './donation.service';
import { commonTestProviders } from '../../../../testing/test-setup';

const BASE = 'http://localhost:5050/api';

describe('DonationService', () => {
  let service: DonationService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [...commonTestProviders()] });
    service = TestBed.inject(DonationService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('createCheckout : POST /donation/checkout avec body', () => {
    const body = { amountCents: 500, type: 'oneshot' as const, email: null, language: 'fr' };
    service.createCheckout(body).subscribe();
    const req = http.expectOne(`${BASE}/donation/checkout`);
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toEqual(body);
    req.flush({ url: 'https://stripe/x' });
  });

  it('getSupporterStatus : GET /donation/supporter-status', () => {
    service.getSupporterStatus().subscribe();
    const req = http.expectOne(`${BASE}/donation/supporter-status`);
    expect(req.request.method).toBe('GET');
    req.flush({});
  });

  it('getMyDonations : défauts limit/offset', () => {
    service.getMyDonations().subscribe();
    const req = http.expectOne((r) => r.url.split('?')[0] === `${BASE}/donation/my-donations`);
    expect(req.request.urlWithParams).toContain('limit=20');
    expect(req.request.urlWithParams).toContain('offset=0');
    req.flush({ items: [], total: 0, limit: 20, offset: 0 });
  });

  it('getMyDonations : paramètres explicites', () => {
    service.getMyDonations(50, 100).subscribe();
    const req = http.expectOne((r) => r.url.split('?')[0] === `${BASE}/donation/my-donations`);
    expect(req.request.urlWithParams).toContain('limit=50');
    expect(req.request.urlWithParams).toContain('offset=100');
    req.flush({ items: [], total: 0, limit: 50, offset: 100 });
  });

  it('createPortalSession : POST /donation/portal avec la langue', () => {
    service.createPortalSession({ language: 'ko' }).subscribe();
    const req = http.expectOne(`${BASE}/donation/portal`);
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toEqual({ language: 'ko' });
    req.flush({ url: 'https://stripe/portal' });
  });

  it('createPortalSession : corps vide par défaut', () => {
    service.createPortalSession().subscribe();
    const req = http.expectOne(`${BASE}/donation/portal`);
    expect(req.request.body).toEqual({});
    req.flush({ url: 'https://stripe/portal' });
  });
});
