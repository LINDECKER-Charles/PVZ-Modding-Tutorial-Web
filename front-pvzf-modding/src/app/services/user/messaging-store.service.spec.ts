import { TestBed } from '@angular/core/testing';
import { TranslateService } from '@ngx-translate/core';
import { of, throwError } from 'rxjs';

import { MessagingStoreService } from './messaging-store.service';
import { ImageSendEvent, MessagingService } from '../request/user/messaging.service';
import { UserRequestService } from '../request/user/user-request.service';
import { makeConversation, makeIncoming, makeMessage } from '../../../testing/message.mock';

describe('MessagingStoreService', () => {
  let rest: jasmine.SpyObj<
    Pick<
      MessagingService,
      | 'listConversations'
      | 'listMessages'
      | 'sendMessage'
      | 'sendImageWithProgress'
      | 'markRead'
      | 'unreadCount'
    >
  >;
  let userRest: jasmine.SpyObj<Pick<UserRequestService, 'getUser'>>;
  let store: MessagingStoreService;

  beforeEach(() => {
    rest = jasmine.createSpyObj('MessagingService', [
      'listConversations',
      'listMessages',
      'sendMessage',
      'sendImageWithProgress',
      'markRead',
      'unreadCount',
    ]);
    rest.listConversations.and.returnValue(of({ items: [], total: 0 }) as never);
    rest.listMessages.and.returnValue(of({ items: [], total: 0 }) as never);
    rest.markRead.and.returnValue(of({ marked: 0 }) as never);
    rest.unreadCount.and.returnValue(of({ count: 0 }) as never);

    userRest = jasmine.createSpyObj('UserRequestService', ['getUser']);
    userRest.getUser.and.returnValue(of({ id: 1 }) as never);

    TestBed.configureTestingModule({
      providers: [
        MessagingStoreService,
        { provide: MessagingService, useValue: rest },
        { provide: UserRequestService, useValue: userRest },
        { provide: TranslateService, useValue: { instant: () => 'Photo' } },
      ],
    });
    store = TestBed.inject(MessagingStoreService);
  });

  it('load : resout l\'id utilisateur + compteur global', async () => {
    userRest.getUser.and.returnValue(of({ id: 42 }) as never);
    rest.unreadCount.and.returnValue(of({ count: 5 }) as never);
    await store.load();
    expect(store.currentUserId()).toBe(42);
    expect(store.unreadTotal()).toBe(5);
  });

  it('loadConversations : trie par updatedAt desc + recompute unread', async () => {
    rest.listConversations.and.returnValue(
      of({
        items: [
          makeConversation({ id: 1, updatedAt: '2026-01-01T00:00:00Z', unreadCount: 2 }),
          makeConversation({ id: 2, updatedAt: '2026-02-01T00:00:00Z', unreadCount: 3 }),
        ],
        total: 2,
      }) as never,
    );
    await store.loadConversations();
    expect(store.conversations().map((c) => c.id)).toEqual([2, 1]);
    expect(store.unreadTotal()).toBe(5);
  });

  it('loadConversations : dernier message photo -> apercu localise (aucun pictogramme)', async () => {
    rest.listConversations.and.returnValue(
      of({
        items: [
          makeConversation({ id: 1, lastMessageBody: null, lastMessageType: 'image' }),
          makeConversation({ id: 2, lastMessageBody: 'salut', lastMessageType: 'text' }),
        ],
        total: 2,
      }) as never,
    );
    await store.loadConversations();
    const body = (id: number) => store.conversations().find((c) => c.id === id)?.lastMessageBody;
    expect(body(1)).toBe('Photo');
    expect(body(2)).toBe('salut');
  });

  it('loadConversations : erreur toleree', async () => {
    rest.listConversations.and.returnValue(throwError(() => new Error('x')));
    await store.loadConversations();
    expect(store.conversations()).toEqual([]);
  });

  it('loadConversation : charge messages (ordre chrono), set actif, markRead', async () => {
    rest.listMessages.and.returnValue(
      of({
        items: [
          makeMessage({ id: 2, createdAt: '2026-01-02T00:00:00Z' }),
          makeMessage({ id: 1, createdAt: '2026-01-01T00:00:00Z' }),
        ],
        total: 2,
      }) as never,
    );
    await store.loadConversation(7);
    expect(store.activeConversationId()).toBe(7);
    expect(store.messages().map((m) => m.id)).toEqual([1, 2]);
    expect(store.loadingMessages()).toBeFalse();
    expect(rest.markRead).toHaveBeenCalledWith(7);
  });

  it('hasMoreMessages : true si moins de messages que le total', async () => {
    rest.listMessages.and.returnValue(of({ items: [makeMessage()], total: 5 }) as never);
    await store.loadConversation(7);
    expect(store.hasMoreMessages()).toBeTrue();
  });

  it('loadOlderMessages : prefixe l\'historique dedoublonne', async () => {
    rest.listMessages.and.returnValue(of({ items: [makeMessage({ id: 3 })], total: 3 }) as never);
    await store.loadConversation(7);

    rest.listMessages.and.returnValue(
      of({ items: [makeMessage({ id: 1, createdAt: '2026-01-01T00:00:00Z' }), makeMessage({ id: 3 })], total: 3 }) as never,
    );
    await store.loadOlderMessages();
    expect(store.messages().map((m) => m.id)).toEqual([1, 3]);
  });

  it('closeConversation : reinitialise l\'actif', async () => {
    await store.loadConversation(7);
    store.closeConversation();
    expect(store.activeConversationId()).toBeNull();
    expect(store.messages()).toEqual([]);
  });

  it('activeConversation : derive de la liste', async () => {
    rest.listConversations.and.returnValue(of({ items: [makeConversation({ id: 7 })], total: 1 }) as never);
    await store.loadConversations();
    rest.listMessages.and.returnValue(of({ items: [], total: 0 }) as never);
    await store.loadConversation(7);
    expect(store.activeConversation()?.id).toBe(7);
  });

  it('send : body vide -> null sans appel', async () => {
    const result = await store.send(1, '   ');
    expect(result).toBeNull();
    expect(rest.sendMessage).not.toHaveBeenCalled();
  });

  it('send : append optimiste + remonte la conversation', async () => {
    rest.listConversations.and.returnValue(of({ items: [makeConversation({ id: 1 })], total: 1 }) as never);
    await store.loadConversations();
    rest.listMessages.and.returnValue(of({ items: [], total: 0 }) as never);
    await store.loadConversation(1);

    const sent = makeMessage({ id: 99, conversationId: 1, body: 'hi', createdAt: '2026-03-01T00:00:00Z' });
    rest.sendMessage.and.returnValue(of(sent));
    const result = await store.send(1, 'hi');

    expect(result).toEqual(sent);
    expect(store.messages().some((m) => m.id === 99)).toBeTrue();
    expect(store.activeConversation()?.lastMessageBody).toBe('hi');
  });

  it('send : erreur propagee', async () => {
    rest.sendMessage.and.returnValue(throwError(() => new Error('boom')));
    await expectAsync(store.send(1, 'hi')).toBeRejectedWithError('boom');
  });

  it('enqueueImageUpload : bulle optimiste -> done append le message + retire la bulle', async () => {
    spyOn(URL, 'createObjectURL').and.returnValue('blob:preview');
    spyOn(URL, 'revokeObjectURL');
    rest.listMessages.and.returnValue(of({ items: [], total: 0 }) as never);
    await store.loadConversation(1);

    const msg = makeMessage({ id: 50, conversationId: 1, type: 'image' });
    rest.sendImageWithProgress.and.returnValue(
      of({ kind: 'progress', progress: 40 } as ImageSendEvent, { kind: 'done', message: msg } as ImageSendEvent),
    );

    const tempId = store.enqueueImageUpload(1, new File(['x'], 'p.png'));

    expect(tempId).not.toBeNull();
    // L'observable `of` émet synchronement : progress puis done -> bulle retirée, message présent.
    expect(store.activeUploads().length).toBe(0);
    expect(store.messages().some((m) => m.id === 50)).toBeTrue();
    expect(URL.revokeObjectURL).toHaveBeenCalledWith('blob:preview');
  });

  it('enqueueImageUpload : erreur => bulle en error, retry resouscrit jusqu au succes', async () => {
    spyOn(URL, 'createObjectURL').and.returnValue('blob:preview');
    spyOn(URL, 'revokeObjectURL');
    rest.listMessages.and.returnValue(of({ items: [], total: 0 }) as never);
    await store.loadConversation(1);

    rest.sendImageWithProgress.and.returnValue(throwError(() => ({ status: 500 })));
    const tempId = store.enqueueImageUpload(1, new File(['x'], 'p.png'))!;

    const upload = store.activeUploads().find((u) => u.tempId === tempId)!;
    expect(upload.status).toBe('error');
    expect(store.hasActiveUploadInProgress()).toBeFalse();

    const msg = makeMessage({ id: 51, conversationId: 1, type: 'image' });
    rest.sendImageWithProgress.and.returnValue(of({ kind: 'done', message: msg } as ImageSendEvent));
    store.retryImageUpload(tempId);

    expect(store.activeUploads().length).toBe(0);
    expect(store.messages().some((m) => m.id === 51)).toBeTrue();
  });

  it('dismissImageUpload : retire la bulle et revoque l aperçu', async () => {
    spyOn(URL, 'createObjectURL').and.returnValue('blob:preview');
    const revoke = spyOn(URL, 'revokeObjectURL');
    rest.listMessages.and.returnValue(of({ items: [], total: 0 }) as never);
    await store.loadConversation(1);

    rest.sendImageWithProgress.and.returnValue(throwError(() => ({ status: 500 })));
    const tempId = store.enqueueImageUpload(1, new File(['x'], 'p.png'))!;
    expect(store.activeUploads().length).toBe(1);

    store.dismissImageUpload(tempId);
    expect(store.activeUploads().length).toBe(0);
    expect(revoke).toHaveBeenCalledWith('blob:preview');
  });

  it('markRead : optimiste sur compteur + persiste', async () => {
    rest.listConversations.and.returnValue(
      of({ items: [makeConversation({ id: 1, unreadCount: 2 })], total: 1 }) as never,
    );
    await store.loadConversations();
    expect(store.unreadTotal()).toBe(2);

    await store.markRead(1);
    expect(store.conversations()[0].unreadCount).toBe(0);
    expect(store.unreadTotal()).toBe(0);
    expect(rest.markRead).toHaveBeenCalledWith(1);
  });

  it('markRead : echec -> refresh compteur', async () => {
    rest.listConversations.and.returnValue(
      of({ items: [makeConversation({ id: 1, unreadCount: 2 })], total: 1 }) as never,
    );
    await store.loadConversations();
    rest.markRead.and.returnValue(throwError(() => new Error('x')));
    rest.unreadCount.and.returnValue(of({ count: 8 }) as never);
    await store.markRead(1);
    expect(store.unreadTotal()).toBe(8);
  });

  it('pushIncoming : conversation active -> append + markRead si pas de soi', async () => {
    store.reset();
    userRest.getUser.and.returnValue(of({ id: 1 }) as never);
    await store.load();
    rest.listMessages.and.returnValue(of({ items: [], total: 0 }) as never);
    await store.loadConversation(3);
    rest.markRead.calls.reset();

    store.pushIncoming(makeIncoming({ id: 77, conversationId: 3, senderId: 2 }));
    expect(store.messages().some((m) => m.id === 77)).toBeTrue();
    expect(rest.markRead).toHaveBeenCalledWith(3);
  });

  it('pushIncoming : conversation connue inactive, non-soi -> incremente unread + remonte', async () => {
    userRest.getUser.and.returnValue(of({ id: 1 }) as never);
    rest.listConversations.and.returnValue(
      of({ items: [makeConversation({ id: 9, unreadCount: 0 })], total: 1 }) as never,
    );
    await store.load();
    await store.loadConversations();

    store.pushIncoming(makeIncoming({ conversationId: 9, senderId: 2, body: 'salut' }));
    const conv = store.conversations().find((c) => c.id === 9);
    expect(conv?.unreadCount).toBe(1);
    expect(conv?.lastMessageBody).toBe('salut');
    expect(store.unreadTotal()).toBe(1);
  });

  it('pushIncoming : unreadTotal autoritatif applique tel quel', async () => {
    userRest.getUser.and.returnValue(of({ id: 1 }) as never);
    rest.listConversations.and.returnValue(
      of({ items: [makeConversation({ id: 9, unreadCount: 0 })], total: 1 }) as never,
    );
    await store.load();
    await store.loadConversations();

    store.pushIncoming(makeIncoming({ conversationId: 9, senderId: 2, unreadTotal: 42 }));
    expect(store.unreadTotal()).toBe(42);
  });

  it('pushIncoming : conversation inconnue -> resync liste', async () => {
    userRest.getUser.and.returnValue(of({ id: 1 }) as never);
    await store.load();
    rest.listConversations.calls.reset();
    rest.listConversations.and.returnValue(of({ items: [], total: 0 }) as never);

    store.pushIncoming(makeIncoming({ conversationId: 999, senderId: 2 }));
    expect(rest.listConversations).toHaveBeenCalled();
  });

  it('pushIncoming : message de soi -> pas de comptage non-lu', async () => {
    userRest.getUser.and.returnValue(of({ id: 1 }) as never);
    rest.listConversations.and.returnValue(
      of({ items: [makeConversation({ id: 9, unreadCount: 0 })], total: 1 }) as never,
    );
    await store.load();
    await store.loadConversations();

    store.pushIncoming(makeIncoming({ conversationId: 9, senderId: 1 }));
    expect(store.conversations().find((c) => c.id === 9)?.unreadCount).toBe(0);
    expect(store.unreadTotal()).toBe(0);
  });

  it('pushIncoming image : apercu localise', async () => {
    userRest.getUser.and.returnValue(of({ id: 1 }) as never);
    rest.listConversations.and.returnValue(
      of({ items: [makeConversation({ id: 9 })], total: 1 }) as never,
    );
    await store.load();
    await store.loadConversations();

    store.pushIncoming(makeIncoming({ conversationId: 9, senderId: 2, type: 'image' }));
    expect(store.conversations().find((c) => c.id === 9)?.lastMessageBody).toBe('Photo');
  });

  it('applyPresence : maj online + lastSeen des conversations concernees', async () => {
    rest.listConversations.and.returnValue(
      of({
        items: [makeConversation({ id: 1, otherUser: { id: 2 } as never })],
        total: 1,
      }) as never,
    );
    await store.loadConversations();

    store.applyPresence({ userId: 2, isOnline: true, lastSeenAt: null });
    expect(store.conversations()[0].otherUser.isOnline).toBeTrue();
    expect(store.conversations()[0].otherUser.lastSeenAt).toBeNull();

    store.applyPresence({ userId: 2, isOnline: false, lastSeenAt: '2026-01-01T00:00:00Z' });
    expect(store.conversations()[0].otherUser.isOnline).toBeFalse();
    expect(store.conversations()[0].otherUser.lastSeenAt).toBe('2026-01-01T00:00:00Z');
  });

  it('applyPresence : aucun interlocuteur correspondant -> no-op', async () => {
    rest.listConversations.and.returnValue(
      of({ items: [makeConversation({ id: 1, otherUser: { id: 2 } as never })], total: 1 }) as never,
    );
    await store.loadConversations();
    const before = store.conversations();
    store.applyPresence({ userId: 999, isOnline: true, lastSeenAt: null });
    expect(store.conversations()).toBe(before);
  });

  it('reset : remet tout a zero', async () => {
    await store.load();
    await store.loadConversation(1);
    store.reset();
    expect(store.conversations()).toEqual([]);
    expect(store.unreadTotal()).toBe(0);
    expect(store.activeConversationId()).toBeNull();
    expect(store.messages()).toEqual([]);
    expect(store.currentUserId()).toBeNull();
  });
});
