import { TestBed } from '@angular/core/testing';
import { HttpEventType } from '@angular/common/http';
import { HttpTestingController } from '@angular/common/http/testing';

import { ImageSendEvent, MessagingService } from './messaging.service';
import { commonTestProviders } from '../../../../testing/test-setup';
import { makeMessage } from '../../../../testing/message.mock';

const BASE = 'http://localhost:5050/api';

describe('MessagingService', () => {
  let service: MessagingService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [...commonTestProviders()] });
    service = TestBed.inject(MessagingService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('getOrCreateConversation : POST avec recipientUserId', () => {
    service.getOrCreateConversation(99).subscribe();
    const req = http.expectOne(`${BASE}/messages/conversations`);
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toEqual({ recipientUserId: 99 });
    req.flush({});
  });

  it('listConversations : GET avec limit/offset', () => {
    service.listConversations(30, 0).subscribe();
    const req = http.expectOne((r) => r.url.split('?')[0] === `${BASE}/messages/conversations`);
    expect(req.request.method).toBe('GET');
    expect(req.request.urlWithParams).toContain('limit=30');
    expect(req.request.urlWithParams).toContain('offset=0');
    req.flush({ items: [], total: 0 });
  });

  it('listMessages : GET sur la conversation', () => {
    service.listMessages(5, 30, 10).subscribe();
    const req = http.expectOne((r) => r.url.split('?')[0] === `${BASE}/messages/conversations/5`);
    expect(req.request.urlWithParams).toContain('limit=30');
    expect(req.request.urlWithParams).toContain('offset=10');
    req.flush({ items: [], total: 0 });
  });

  it('sendMessage : POST /messages avec conversationId + body', () => {
    service.sendMessage(5, 'hi').subscribe();
    const req = http.expectOne(`${BASE}/messages`);
    expect(req.request.body).toEqual({ conversationId: 5, body: 'hi' });
    req.flush(makeMessage());
  });

  it('markRead : POST sur read', () => {
    service.markRead(5).subscribe();
    const req = http.expectOne(`${BASE}/messages/conversations/5/read`);
    expect(req.request.method).toBe('POST');
    req.flush({ marked: 1 });
  });

  it('unreadCount : GET unread-count', () => {
    service.unreadCount().subscribe();
    const req = http.expectOne(`${BASE}/messages/unread-count`);
    expect(req.request.method).toBe('GET');
    req.flush({ count: 3 });
  });

  it('sendImageWithProgress : emet progress puis done, filtre les events intermediaires', () => {
    const events: ImageSendEvent[] = [];
    const file = new File(['x'], 'p.png', { type: 'image/png' });
    service.sendImageWithProgress(5, file).subscribe((e) => events.push(e));

    const req = http.expectOne(`${BASE}/messages/5/images`);
    expect(req.request.method).toBe('POST');
    expect(req.request.body instanceof FormData).toBeTrue();
    expect(req.request.withCredentials).toBeTrue();

    req.event({ type: HttpEventType.Sent });
    req.event({ type: HttpEventType.UploadProgress, loaded: 50, total: 100 });
    const message = makeMessage({ type: 'image' });
    req.flush(message);

    expect(events.length).toBe(2);
    expect(events[0]).toEqual({ kind: 'progress', progress: 50 });
    expect(events[1]).toEqual({ kind: 'done', message });
  });

  it('sendImageWithProgress : progress 0 si total absent', () => {
    const events: ImageSendEvent[] = [];
    service
      .sendImageWithProgress(5, new File(['x'], 'p.png'))
      .subscribe((e) => events.push(e));

    const req = http.expectOne(`${BASE}/messages/5/images`);
    req.event({ type: HttpEventType.UploadProgress, loaded: 10 });
    req.flush(makeMessage());

    expect(events[0]).toEqual({ kind: 'progress', progress: 0 });
  });
});
