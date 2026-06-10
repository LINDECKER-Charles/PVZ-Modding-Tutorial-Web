import { TestBed } from '@angular/core/testing';
import { HttpTestingController } from '@angular/common/http/testing';

import { FriendRequestService } from './friend-request';
import { commonTestProviders } from '../../../../testing/test-setup';

describe('FriendRequestService', () => {
  let service: FriendRequestService;
  let httpMock: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [...commonTestProviders()],
    });
    service = TestBed.inject(FriendRequestService);
    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => httpMock.verify());

  it('sendRequest POST /friend/request avec le slug', () => {
    let result: unknown;
    service.sendRequest('bob').subscribe((v) => (result = v));

    const req = httpMock.expectOne((r) => r.url.endsWith('/api/friend/request'));
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toEqual({ slug: 'bob' });
    expect(req.request.withCredentials).toBeTrue();
    req.flush({ success: true, message: 'ok' });
    expect(result).toEqual({ success: true, message: 'ok' });
  });

  it('acceptRequest POST /friend/accept', () => {
    service.acceptRequest('bob').subscribe();

    const req = httpMock.expectOne((r) => r.url.endsWith('/api/friend/accept'));
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toEqual({ slug: 'bob' });
    req.flush({ success: true, message: 'ok' });
  });

  it('rejectRequest POST /friend/reject', () => {
    service.rejectRequest('bob').subscribe();

    const req = httpMock.expectOne((r) => r.url.endsWith('/api/friend/reject'));
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toEqual({ slug: 'bob' });
    req.flush({ success: true, message: 'ok' });
  });

  it('cancelRequest DELETE /friend/request avec un corps', () => {
    service.cancelRequest('bob').subscribe();

    const req = httpMock.expectOne((r) => r.url.endsWith('/api/friend/request'));
    expect(req.request.method).toBe('DELETE');
    expect(req.request.body).toEqual({ slug: 'bob' });
    req.flush({ success: true, message: 'ok' });
  });

  it('removeFriend DELETE /friend/friend avec un corps', () => {
    service.removeFriend('bob').subscribe();

    const req = httpMock.expectOne((r) => r.url.endsWith('/api/friend/friend'));
    expect(req.request.method).toBe('DELETE');
    expect(req.request.body).toEqual({ slug: 'bob' });
    req.flush({ success: true, message: 'ok' });
  });

  it('getFriends GET /friend/list', () => {
    let result: unknown;
    service.getFriends().subscribe((v) => (result = v));

    const req = httpMock.expectOne((r) => r.url.endsWith('/api/friend/list'));
    expect(req.request.method).toBe('GET');
    req.flush([{ slug: 'bob' }]);
    expect(result).toEqual([{ slug: 'bob' }]);
  });

  it('getReceivedRequests GET /friend/requests/received', () => {
    service.getReceivedRequests().subscribe();

    const req = httpMock.expectOne((r) => r.url.endsWith('/api/friend/requests/received'));
    expect(req.request.method).toBe('GET');
    req.flush([]);
  });

  it('getSentRequests GET /friend/requests/sent', () => {
    service.getSentRequests().subscribe();

    const req = httpMock.expectOne((r) => r.url.endsWith('/api/friend/requests/sent'));
    expect(req.request.method).toBe('GET');
    req.flush([]);
  });
});
