import { TestBed } from '@angular/core/testing';
import { HttpTestingController } from '@angular/common/http/testing';

import { ModerationService } from './moderation.service';
import { commonTestProviders } from '../../../../testing/test-setup';

const BASE = 'http://localhost:5050/api';

describe('ModerationService', () => {
  let service: ModerationService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [...commonTestProviders()] });
    service = TestBed.inject(ModerationService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('getDashboard : GET /moderation/dashboard', () => {
    service.getDashboard().subscribe();
    const req = http.expectOne(`${BASE}/moderation/dashboard`);
    expect(req.request.method).toBe('GET');
    req.flush({});
  });

  it('freezeUser : POST avec motif', () => {
    service.freezeUser(7, 'spam').subscribe();
    const req = http.expectOne(`${BASE}/moderation/users/7/freeze`);
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toEqual({ reason: 'spam' });
    req.flush({ success: true });
  });

  it('unfreezeUser : POST sans body', () => {
    service.unfreezeUser(7).subscribe();
    const req = http.expectOne(`${BASE}/moderation/users/7/unfreeze`);
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toBeNull();
    req.flush({ success: true });
  });

  it('hideTopic / unhideTopic', () => {
    service.hideTopic(3, 'r').subscribe();
    http.expectOne(`${BASE}/moderation/topics/3/hide`).flush({});
    service.unhideTopic(3).subscribe();
    http.expectOne(`${BASE}/moderation/topics/3/unhide`).flush({});
  });

  it('hideComment / unhideComment', () => {
    service.hideComment(5, 'r').subscribe();
    http.expectOne(`${BASE}/moderation/comments/5/hide`).flush({});
    service.unhideComment(5).subscribe();
    http.expectOne(`${BASE}/moderation/comments/5/unhide`).flush({});
  });

  it('reportComment / reportMessage ciblent les endpoints dedies', () => {
    service.reportComment(9, 'abus').subscribe();
    const c = http.expectOne(`${BASE}/comments/9/report`);
    expect(c.request.body).toEqual({ reason: 'abus' });
    c.flush({});

    service.reportMessage(11, 'abus').subscribe();
    const m = http.expectOne(`${BASE}/messages/11/report`);
    expect(m.request.body).toEqual({ reason: 'abus' });
    m.flush({});
  });

  it('getReports : params page/pageSize, status/type omis si absents', () => {
    service.getReports().subscribe();
    const req = http.expectOne((r) => r.url.split('?')[0] === `${BASE}/admin/reports`);
    expect(req.request.method).toBe('GET');
    expect(req.request.urlWithParams).toContain('page=1');
    expect(req.request.urlWithParams).toContain('pageSize=20');
    expect(req.request.urlWithParams).not.toContain('status=');
    expect(req.request.urlWithParams).not.toContain('type=');
    req.flush({ items: [], total: 0 });
  });

  it('getReports : status/type propages quand fournis', () => {
    service.getReports(2, 50, 'open', 'comment').subscribe();
    const req = http.expectOne((r) => r.url.split('?')[0] === `${BASE}/admin/reports`);
    expect(req.request.urlWithParams).toContain('page=2');
    expect(req.request.urlWithParams).toContain('pageSize=50');
    expect(req.request.urlWithParams).toContain('status=open');
    expect(req.request.urlWithParams).toContain('type=comment');
    req.flush({ items: [], total: 0 });
  });

  it('resolveReport / rejectReport : note optionnelle (undefined si vide)', () => {
    service.resolveReport(1, 'ok').subscribe();
    const r = http.expectOne(`${BASE}/admin/reports/1/resolve`);
    expect(r.request.body).toEqual({ note: 'ok' });
    r.flush({});

    service.rejectReport(2).subscribe();
    const j = http.expectOne(`${BASE}/admin/reports/2/reject`);
    expect(j.request.body).toEqual({ note: undefined });
    j.flush({});
  });
});
