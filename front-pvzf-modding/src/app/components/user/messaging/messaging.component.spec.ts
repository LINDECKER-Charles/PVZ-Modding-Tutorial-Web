import { TestBed } from '@angular/core/testing';
import { signal } from '@angular/core';
import { ActivatedRoute, ParamMap, Router, convertToParamMap } from '@angular/router';
import { of, throwError, Subject } from 'rxjs';

import { MessagingComponent } from './messaging.component';
import { MessagingStoreService } from '../../../services/user/messaging-store.service';
import { AuthService } from '../../../services/request/auth.service';
import { LanguageService } from '../../../services/core/language';
import { ToastService } from '../../../services/toaster/toast.service';
import { ModerationService } from '../../../services/request/moderation/moderation.service';
import { commonTestProviders } from '../../../../testing/test-setup';
import { makeConversation, makeConversationUser, makeMessage } from '../../../../testing/message.mock';
import { ConversationDto, MessageDto, PendingImageUpload } from '../../../models/user/message.model';
import { ServiceResult } from '../../../models/user/friend.model';

describe('MessagingComponent (logic)', () => {
  let store: ReturnType<typeof buildStoreStub>;
  let toaster: jasmine.SpyObj<ToastService>;
  let moderation: jasmine.SpyObj<ModerationService>;
  let router: jasmine.SpyObj<Router>;
  let frozen: ReturnType<typeof signal<boolean>>;
  let paramMap: Subject<ParamMap>;

  function buildStoreStub() {
    return {
      conversations: signal([makeConversation()]),
      activeConversationId: signal<number | null>(null),
      activeConversation: signal<ConversationDto | null>(null),
      messages: signal<MessageDto[]>([]),
      loadingMessages: signal(false),
      hasMoreMessages: signal(false),
      currentUserId: signal(1),
      unreadTotal: signal(0),
      activeUploads: signal<PendingImageUpload[]>([]),
      hasActiveUploadInProgress: signal(false),
      loadConversations: jasmine.createSpy('loadConversations').and.resolveTo(undefined),
      loadConversation: jasmine.createSpy('loadConversation').and.resolveTo(undefined),
      closeConversation: jasmine.createSpy('closeConversation'),
      send: jasmine.createSpy('send').and.resolveTo(undefined),
      enqueueImageUpload: jasmine.createSpy('enqueueImageUpload').and.returnValue('up_1'),
      retryImageUpload: jasmine.createSpy('retryImageUpload'),
      dismissImageUpload: jasmine.createSpy('dismissImageUpload'),
      loadOlderMessages: jasmine.createSpy('loadOlderMessages').and.resolveTo(undefined),
    };
  }

  function build(): MessagingComponent {
    paramMap = new Subject();
    store = buildStoreStub();

    toaster = jasmine.createSpyObj<ToastService>('ToastService', ['success', 'error']);
    moderation = jasmine.createSpyObj<ModerationService>('ModerationService', ['reportMessage']);
    moderation.reportMessage.and.returnValue(of({} as ServiceResult));
    router = jasmine.createSpyObj<Router>('Router', ['navigate']);
    router.navigate.and.resolveTo(true);
    frozen = signal(false);

    TestBed.configureTestingModule({
      imports: [MessagingComponent],
      providers: [
        ...commonTestProviders(),
        { provide: MessagingStoreService, useValue: store },
        { provide: ToastService, useValue: toaster },
        { provide: ModerationService, useValue: moderation },
        { provide: Router, useValue: router },
        { provide: LanguageService, useValue: { current: () => 'en' } },
        { provide: AuthService, useValue: { isFrozenSignal: frozen } },
        { provide: ActivatedRoute, useValue: { paramMap: paramMap.asObservable() } },
      ],
    });

    return TestBed.createComponent(MessagingComponent).componentInstance;
  }

  afterEach(() => TestBed.resetTestingModule());

  // ===== init / routing =====

  it('ngOnInit charge les conversations et réagit au paramMap', async () => {
    const c = build();
    await c.ngOnInit();
    expect(store.loadConversations).toHaveBeenCalled();

    paramMap.next(convertToParamMap({ conversationId: '7' }));
    expect(store.loadConversation).toHaveBeenCalledWith(7);

    paramMap.next(convertToParamMap({}));
    expect(store.closeConversation).toHaveBeenCalled();
  });

  it('ne recharge pas une conversation déjà active', async () => {
    const c = build();
    await c.ngOnInit();
    store.activeConversationId.set(7);
    paramMap.next(convertToParamMap({ conversationId: '7' }));
    expect(store.loadConversation).not.toHaveBeenCalled();
  });

  // ===== filteredConversations =====

  it('filteredConversations filtre par nom et aperçu', () => {
    const c = build();
    store.conversations.set([
      makeConversation({ id: 1, otherUser: makeConversationUser({ username: 'Alice' }), lastMessageBody: 'hello' }),
      makeConversation({ id: 2, otherUser: makeConversationUser({ username: 'Bob' }), lastMessageBody: 'fusion' }),
    ]);
    c.search.set('ali');
    expect(c.filteredConversations().map((x) => x.id)).toEqual([1]);
    c.search.set('fusion');
    expect(c.filteredConversations().map((x) => x.id)).toEqual([2]);
    c.search.set('');
    expect(c.filteredConversations().length).toBe(2);
  });

  // ===== threadItems jour =====

  it('threadItems insère un séparateur de jour au changement de date', () => {
    const c = build();
    const today = new Date().toISOString();
    const old = '2020-01-01T10:00:00.000Z';
    store.messages.set([
      makeMessage({ id: 1, createdAt: old }),
      makeMessage({ id: 2, createdAt: old }),
      makeMessage({ id: 3, createdAt: today }),
    ]);
    const items = c.threadItems();
    expect(items[0].dayLabel).not.toBeNull(); // premier message: label
    expect(items[1].dayLabel).toBeNull();     // même jour: pas de séparateur
    expect(items[2].dayLabel).toBe('today');
  });

  // ===== computed gating =====

  it('canSend exige conversation active, brouillon, pas gelé/sending', () => {
    const c = build();
    expect(c.canSend()).toBeFalse();
    store.activeConversationId.set(7);
    c.draft.set('hi');
    expect(c.canSend()).toBeTrue();
    frozen.set(true);
    expect(c.canSend()).toBeFalse();
    frozen.set(false);
    c.draft.set('   ');
    expect(c.canSend()).toBeFalse();
  });

  it('canAttach et uploading suivent l état d upload du store', () => {
    const c = build();
    store.activeConversationId.set(7);
    expect(c.canAttach()).toBeTrue();
    store.hasActiveUploadInProgress.set(true);
    expect(c.uploading()).toBeTrue();
    expect(c.canAttach()).toBeFalse();
  });

  it('canSend reste vrai pendant un upload d image (texte utilisable)', () => {
    const c = build();
    store.activeConversationId.set(7);
    c.draft.set('hi');
    store.hasActiveUploadInProgress.set(true);
    expect(c.canSend()).toBeTrue();
  });

  // ===== send =====

  it('send envoie le brouillon trimé et vide le champ', async () => {
    const c = build();
    store.activeConversationId.set(7);
    c.draft.set('  hello  ');
    await c.send();
    expect(store.send).toHaveBeenCalledWith(7, 'hello');
    expect(c.draft()).toBe('');
    expect(c.sending()).toBeFalse();
  });

  it('send no-op sans conversation ou corps vide', async () => {
    const c = build();
    c.draft.set('hi'); // pas de conversation active
    await c.send();
    expect(store.send).not.toHaveBeenCalled();
  });

  it('send toaste une erreur en cas d échec', async () => {
    const c = build();
    store.activeConversationId.set(7);
    store.send.and.rejectWith(new Error('x'));
    c.draft.set('hi');
    await c.send();
    expect(toaster.error).toHaveBeenCalled();
    expect(c.sending()).toBeFalse();
  });

  it('onKeydown Enter envoie, Shift+Enter non', () => {
    const c = build();
    store.activeConversationId.set(7);
    c.draft.set('hi');
    const enter = new KeyboardEvent('keydown', { key: 'Enter' });
    spyOn(enter, 'preventDefault');
    c.onKeydown(enter);
    expect(enter.preventDefault).toHaveBeenCalled();
    expect(store.send).toHaveBeenCalled();

    store.send.calls.reset();
    c.onKeydown(new KeyboardEvent('keydown', { key: 'Enter', shiftKey: true }));
    expect(store.send).not.toHaveBeenCalled();
  });

  it('onDraftInput met à jour le brouillon', () => {
    const c = build();
    c.onDraftInput({ target: { value: 'typed' } } as unknown as Event);
    expect(c.draft()).toBe('typed');
  });

  // ===== navigation =====

  it('openConversation et backToList naviguent', () => {
    const c = build();
    c.openConversation(makeConversation({ id: 9 }));
    expect(router.navigate).toHaveBeenCalledWith(['/', 'en', 'messages', 9]);
    c.backToList();
    expect(router.navigate).toHaveBeenCalledWith(['/', 'en', 'messages']);
  });

  // ===== upload image =====

  it('onFileSelected rejette un type non autorisé', () => {
    const c = build();
    store.activeConversationId.set(7);
    const file = new File(['x'], 'a.txt', { type: 'text/plain' });
    c.onFileSelected({ target: { files: [file], value: '' } } as unknown as Event);
    expect(toaster.error).toHaveBeenCalled();
    expect(store.enqueueImageUpload).not.toHaveBeenCalled();
  });

  it('onFileSelected rejette un fichier trop volumineux', () => {
    const c = build();
    store.activeConversationId.set(7);
    const big = new File([new Uint8Array(2)], 'a.png', { type: 'image/png' });
    Object.defineProperty(big, 'size', { value: 11 * 1024 * 1024 });
    c.onFileSelected({ target: { files: [big], value: '' } } as unknown as Event);
    expect(toaster.error).toHaveBeenCalled();
    expect(store.enqueueImageUpload).not.toHaveBeenCalled();
  });

  it('onFileSelected délègue l envoi optimiste au store pour une image valide', () => {
    const c = build();
    store.activeConversationId.set(7);
    const file = new File(['x'], 'a.png', { type: 'image/png' });
    Object.defineProperty(file, 'size', { value: 1000 });
    c.onFileSelected({ target: { files: [file], value: '' } } as unknown as Event);
    expect(store.enqueueImageUpload).toHaveBeenCalledWith(7, file);
  });

  it('retryUpload / dismissUpload délèguent au store', () => {
    const c = build();
    c.retryUpload('up_42');
    expect(store.retryImageUpload).toHaveBeenCalledWith('up_42');
    c.dismissUpload('up_42');
    expect(store.dismissImageUpload).toHaveBeenCalledWith('up_42');
  });

  it('trackUpload renvoie le tempId', () => {
    const c = build();
    expect(c.trackUpload(0, { tempId: 'up_9' } as PendingImageUpload)).toBe('up_9');
  });

  // ===== lightbox =====

  it('openLightbox / closeLightbox', () => {
    const c = build();
    c.openLightbox(null);
    expect(c.lightboxSrc()).toBeNull();
    c.openLightbox('http://i/1.png');
    expect(c.lightboxSrc()).toBe('http://i/1.png');
    c.closeLightbox();
    expect(c.lightboxSrc()).toBeNull();
  });

  // ===== isMine / canReport / lastIsMine =====

  it('isMine / canReport selon l expéditeur', () => {
    const c = build();
    expect(c.isMine(makeMessage({ senderId: 1 }))).toBeTrue();
    expect(c.isMine(makeMessage({ senderId: 2 }))).toBeFalse();
    expect(c.canReport(makeMessage({ senderId: 2 }))).toBeTrue();
    expect(c.canReport(makeMessage({ senderId: 1 }))).toBeFalse();
  });

  it('lastIsMine vrai seulement pour la conversation active dont le dernier message est le mien', () => {
    const c = build();
    store.activeConversationId.set(3);
    store.messages.set([makeMessage({ senderId: 2 }), makeMessage({ senderId: 1 })]);
    expect(c.lastIsMine(makeConversation({ id: 3 }))).toBeTrue();
    expect(c.lastIsMine(makeConversation({ id: 9 }))).toBeFalse();
  });

  // ===== signalement =====

  it('openReport / cancelReport / confirmReport', async () => {
    const c = build();
    c.openReport(makeMessage({ id: 5 }));
    expect(c.reportTargetId()).toBe(5);
    await c.confirmReport('abuse');
    expect(moderation.reportMessage).toHaveBeenCalledWith(5, 'abuse');
    expect(toaster.success).toHaveBeenCalled();
    expect(c.reportTargetId()).toBeNull();
  });

  it('confirmReport no-op sans cible', async () => {
    const c = build();
    await c.confirmReport('x');
    expect(moderation.reportMessage).not.toHaveBeenCalled();
  });

  it('confirmReport remonte l erreur', async () => {
    const c = build();
    c.reportTargetId.set(5);
    moderation.reportMessage.and.returnValue(throwError(() => ({ error: { message: 'rep-fail' } })));
    await c.confirmReport('x');
    expect(toaster.error).toHaveBeenCalledWith('rep-fail');
  });

  // ===== recherche =====

  it('onSearchInput / clearSearch', () => {
    const c = build();
    c.onSearchInput({ target: { value: 'q' } } as unknown as Event);
    expect(c.search()).toBe('q');
    c.clearSearch();
    expect(c.search()).toBe('');
  });

  // ===== dayLabelText / presenceText =====

  it('dayLabelText traduit today/yesterday et formate sinon', () => {
    const c = build();
    expect(c.dayLabelText('today')).toBe('messaging.dayToday');
    expect(c.dayLabelText('yesterday')).toBe('messaging.dayYesterday');
    expect(typeof c.dayLabelText('2020-1-1')).toBe('string');
  });

  it('presenceText : en ligne / hors ligne / dernier vu', () => {
    const c = build();
    expect(c.presenceText({ isOnline: true, lastSeenAt: null })).toBe('messaging.onlineNow');
    expect(c.presenceText({ isOnline: false, lastSeenAt: null })).toBe('messaging.offline');
    expect(c.presenceText({ isOnline: false, lastSeenAt: new Date().toISOString() })).toBe('messaging.lastSeen');
  });

  // ===== track / loadOlder =====

  it('trackConversation / trackThreadItem renvoient les ids', () => {
    const c = build();
    expect(c.trackConversation(0, makeConversation({ id: 4 }))).toBe(4);
    expect(c.trackThreadItem(0, { message: makeMessage({ id: 8 }), dayLabel: null })).toBe(8);
  });

  it('loadOlder délègue au store', async () => {
    const c = build();
    await c.loadOlder();
    expect(store.loadOlderMessages).toHaveBeenCalled();
  });

  it('openFilePicker no-op si attache impossible', () => {
    const c = build();
    // pas de conversation active => canAttach false
    expect(() => c.openFilePicker()).not.toThrow();
  });
});
