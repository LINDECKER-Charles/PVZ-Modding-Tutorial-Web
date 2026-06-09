import { TestBed } from '@angular/core/testing';
import { of, throwError } from 'rxjs';

import { NotificationStoreService } from './notification-store.service';
import { NotificationService } from '../request/user/notification.service';
import { NotificationDto } from '../../models/user/notification.model';

function notif(over: Partial<NotificationDto> = {}): NotificationDto {
  return {
    id: 1,
    type: 't',
    message: 'm',
    link: null,
    metadataJson: null,
    isRead: false,
    createdAt: '2026-01-01T00:00:00Z',
    ...over,
  };
}

describe('NotificationStoreService', () => {
  let rest: jasmine.SpyObj<
    Pick<NotificationService, 'list' | 'unreadCount' | 'markRead' | 'markAllRead' | 'clearAll'>
  >;
  let store: NotificationStoreService;

  beforeEach(() => {
    rest = jasmine.createSpyObj('NotificationService', [
      'list',
      'unreadCount',
      'markRead',
      'markAllRead',
      'clearAll',
    ]);
    rest.unreadCount.and.returnValue(of({ count: 0 }));
    rest.list.and.returnValue(of({ items: [], total: 0 }) as never);
    rest.markRead.and.returnValue(of(void 0));
    rest.markAllRead.and.returnValue(of(void 0));
    rest.clearAll.and.returnValue(of(void 0));

    TestBed.configureTestingModule({
      providers: [
        NotificationStoreService,
        { provide: NotificationService, useValue: rest },
      ],
    });
    store = TestBed.inject(NotificationStoreService);
  });

  it('load : hydrate unread + items', async () => {
    rest.unreadCount.and.returnValue(of({ count: 3 }));
    rest.list.and.returnValue(of({ items: [notif({ id: 1 }), notif({ id: 2 })], total: 2 }) as never);

    await store.load();

    expect(store.unreadCount()).toBe(3);
    expect(store.items().length).toBe(2);
  });

  it('load : erreur reseau toleree (reste a 0)', async () => {
    rest.unreadCount.and.returnValue(throwError(() => new Error('net')));
    await store.load();
    expect(store.unreadCount()).toBe(0);
    expect(store.items()).toEqual([]);
  });

  it('preview : borne a PREVIEW_SIZE', async () => {
    const many = Array.from({ length: 15 }, (_, i) => notif({ id: i + 1 }));
    rest.list.and.returnValue(of({ items: many, total: 15 }) as never);
    await store.load();
    expect(store.preview().length).toBe(NotificationStoreService.PREVIEW_SIZE);
  });

  it('refreshUnreadCount : maj seule du compteur', async () => {
    rest.unreadCount.and.returnValue(of({ count: 7 }));
    await store.refreshUnreadCount();
    expect(store.unreadCount()).toBe(7);
  });

  it('pushIncoming : prefixe + incremente si non lue', () => {
    store.pushIncoming(notif({ id: 5, isRead: false }));
    expect(store.items()[0].id).toBe(5);
    expect(store.unreadCount()).toBe(1);
  });

  it('pushIncoming : deja lue -> pas d\'increment', () => {
    store.pushIncoming(notif({ id: 5, isRead: true }));
    expect(store.unreadCount()).toBe(0);
  });

  it('pushIncoming : doublon ignore', () => {
    store.pushIncoming(notif({ id: 5 }));
    store.pushIncoming(notif({ id: 5 }));
    expect(store.items().length).toBe(1);
    expect(store.unreadCount()).toBe(1);
  });

  it('markRead : optimiste + persiste', async () => {
    store.pushIncoming(notif({ id: 5, isRead: false }));
    await store.markRead(5);
    expect(store.items().find((n) => n.id === 5)?.isRead).toBeTrue();
    expect(store.unreadCount()).toBe(0);
    expect(rest.markRead).toHaveBeenCalledWith(5);
  });

  it('markRead : deja lue -> no-op (pas d\'appel REST)', async () => {
    store.pushIncoming(notif({ id: 5, isRead: true }));
    await store.markRead(5);
    expect(rest.markRead).not.toHaveBeenCalled();
  });

  it('markRead : echec -> resync compteur', async () => {
    rest.markRead.and.returnValue(throwError(() => new Error('x')));
    rest.unreadCount.and.returnValue(of({ count: 9 }));
    store.pushIncoming(notif({ id: 5, isRead: false }));
    await store.markRead(5);
    expect(store.unreadCount()).toBe(9);
  });

  it('markAllRead : tout lu + compteur 0', async () => {
    store.pushIncoming(notif({ id: 1 }));
    store.pushIncoming(notif({ id: 2 }));
    await store.markAllRead();
    expect(store.items().every((n) => n.isRead)).toBeTrue();
    expect(store.unreadCount()).toBe(0);
    expect(rest.markAllRead).toHaveBeenCalled();
  });

  it('markAllRead : deja a 0 -> no-op', async () => {
    await store.markAllRead();
    expect(rest.markAllRead).not.toHaveBeenCalled();
  });

  it('clearAll : vide tout + persiste', async () => {
    store.pushIncoming(notif({ id: 1 }));
    await store.clearAll();
    expect(store.items()).toEqual([]);
    expect(store.unreadCount()).toBe(0);
    expect(rest.clearAll).toHaveBeenCalled();
  });

  it('clearAll : deja vide -> no-op', async () => {
    await store.clearAll();
    expect(rest.clearAll).not.toHaveBeenCalled();
  });

  it('clearAll : echec -> recharge via load', async () => {
    store.pushIncoming(notif({ id: 1 }));
    rest.clearAll.and.returnValue(throwError(() => new Error('x')));
    rest.unreadCount.and.returnValue(of({ count: 1 }));
    rest.list.and.returnValue(of({ items: [notif({ id: 1 })], total: 1 }) as never);
    await store.clearAll();
    // load() est un fire-and-forget (void) declenche dans le catch : on draine la microtask queue.
    await Promise.resolve();
    await Promise.resolve();
    expect(store.items().length).toBe(1);
  });

  it('reset : remet a zero', () => {
    store.pushIncoming(notif({ id: 1 }));
    store.reset();
    expect(store.items()).toEqual([]);
    expect(store.unreadCount()).toBe(0);
  });
});
