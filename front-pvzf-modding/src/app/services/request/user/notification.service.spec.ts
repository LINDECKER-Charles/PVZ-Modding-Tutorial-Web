import { TestBed } from '@angular/core/testing';
import { HttpTestingController } from '@angular/common/http/testing';

import { NotificationService } from './notification.service';
import { commonTestProviders } from '../../../../testing/test-setup';

const BASE = 'http://localhost:5050/api';

describe('NotificationService', () => {
  let service: NotificationService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [...commonTestProviders()] });
    service = TestBed.inject(NotificationService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('list : GET /notifications avec limit/offset', () => {
    service.list(10, 20).subscribe();
    const req = http.expectOne((r) => r.url.split('?')[0] === `${BASE}/notifications`);
    expect(req.request.method).toBe('GET');
    expect(req.request.urlWithParams).toContain('limit=10');
    expect(req.request.urlWithParams).toContain('offset=20');
    req.flush({ items: [], total: 0, limit: 10, offset: 20 });
  });

  it('unreadCount : GET /notifications/unread-count', () => {
    service.unreadCount().subscribe();
    const req = http.expectOne(`${BASE}/notifications/unread-count`);
    expect(req.request.method).toBe('GET');
    req.flush({ count: 3 });
  });

  it('markRead : POST /notifications/:id/read', () => {
    service.markRead(7).subscribe();
    const req = http.expectOne(`${BASE}/notifications/7/read`);
    expect(req.request.method).toBe('POST');
    req.flush(null);
  });

  it('markAllRead : POST /notifications/read-all', () => {
    service.markAllRead().subscribe();
    const req = http.expectOne(`${BASE}/notifications/read-all`);
    expect(req.request.method).toBe('POST');
    req.flush(null);
  });

  it('clearAll : DELETE /notifications', () => {
    service.clearAll().subscribe();
    const req = http.expectOne(`${BASE}/notifications`);
    expect(req.request.method).toBe('DELETE');
    req.flush(null);
  });
});
