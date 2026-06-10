import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideZonelessChangeDetection } from '@angular/core';
import { ActivatedRoute, convertToParamMap, provideRouter, Router } from '@angular/router';
import { TranslateModule } from '@ngx-translate/core';
import { of, throwError } from 'rxjs';

import { FriendList } from './friend-list';
import { FriendRequestService } from '../../../services/request/user/friend-request';
import { MessagingService } from '../../../services/request/user/messaging.service';
import { ToastService } from '../../../services/toaster/toast.service';
import { ValidationService } from '../../../services/utils/validation.service';
import { LanguageService } from '../../../services/core/language';
import { FriendRequestDto, UserPreview } from '../../../models/user/friend.model';

function preview(over: Partial<UserPreview> = {}): UserPreview {
  return { id: 1, slug: 'duck', username: 'Ducky', ...over } as UserPreview;
}

function request(over: Partial<FriendRequestDto> = {}): FriendRequestDto {
  return {
    requestSenderId: 1,
    requestGetterId: 2,
    createdAt: '2026-01-01T00:00:00Z',
    isAccepted: null,
    requestSender: preview({ slug: 'sender' }),
    requestGetter: preview({ slug: 'getter' }),
    ...over,
  } as FriendRequestDto;
}

describe('FriendList', () => {
  let component: FriendList;
  let fixture: ComponentFixture<FriendList>;

  let friendSvc: Record<'getFriends' | 'getReceivedRequests' | 'getSentRequests' | 'sendRequest'
    | 'acceptRequest' | 'rejectRequest' | 'cancelRequest' | 'removeFriend', jasmine.Spy>;
  let messaging: { getOrCreateConversation: jasmine.Spy };
  let toaster: { success: jasmine.Spy; error: jasmine.Spy };
  let validation: { validSlug: jasmine.Spy };

  function configure(): void {
    friendSvc = {
      getFriends: jasmine.createSpy('getFriends').and.returnValue(of([preview()])),
      getReceivedRequests: jasmine
        .createSpy('getReceivedRequests')
        .and.returnValue(of([request(), request({ isAccepted: true })])),
      getSentRequests: jasmine.createSpy('getSentRequests').and.returnValue(of([request()])),
      sendRequest: jasmine.createSpy('sendRequest').and.returnValue(of({ message: 'sent' })),
      acceptRequest: jasmine.createSpy('acceptRequest').and.returnValue(of({ message: 'ok' })),
      rejectRequest: jasmine.createSpy('rejectRequest').and.returnValue(of({ message: 'ok' })),
      cancelRequest: jasmine.createSpy('cancelRequest').and.returnValue(of({ message: 'ok' })),
      removeFriend: jasmine.createSpy('removeFriend').and.returnValue(of({ message: 'ok' })),
    };
    messaging = {
      getOrCreateConversation: jasmine
        .createSpy('getOrCreateConversation')
        .and.returnValue(of({ id: 99 })),
    };
    toaster = { success: jasmine.createSpy('success'), error: jasmine.createSpy('error') };
    validation = { validSlug: jasmine.createSpy('validSlug').and.returnValue(true) };

    TestBed.configureTestingModule({
      imports: [FriendList, TranslateModule.forRoot()],
      providers: [
        provideZonelessChangeDetection(),
        provideRouter([]),
        { provide: ActivatedRoute, useValue: { snapshot: { paramMap: convertToParamMap({}) } } },
        { provide: FriendRequestService, useValue: friendSvc },
        { provide: MessagingService, useValue: messaging },
        { provide: ToastService, useValue: toaster },
        { provide: ValidationService, useValue: validation },
        { provide: LanguageService, useValue: { current: () => 'en' } },
      ],
    });

    fixture = TestBed.createComponent(FriendList);
    component = fixture.componentInstance;
  }

  async function init(): Promise<void> {
    fixture.detectChanges();
    await fixture.whenStable();
  }

  beforeEach(() => configure());

  it('charge amis/demandes au démarrage et calcule les compteurs pending', async () => {
    await init();
    expect(component.friends().length).toBe(1);
    expect(component.receivedRequests().length).toBe(2);
    expect(component.pendingReceivedCount()).toBe(1); // une seule isAccepted === null
    expect(component.pendingSentCount()).toBe(1);
    expect(component.loading()).toBeFalse();
  });

  it('loadAll : erreur => toast et loading false', async () => {
    friendSvc.getFriends.and.returnValue(throwError(() => ({ error: { message: 'load-fail' } })));
    await init();
    expect(toaster.error).toHaveBeenCalledWith('load-fail');
    expect(component.loading()).toBeFalse();
  });

  it('onFriendSlugInput normalise (trim + lowercase)', async () => {
    await init();
    component.onFriendSlugInput({ target: { value: '  DUCK  ' } } as unknown as Event);
    expect(component.friendSlug()).toBe('duck');
  });

  describe('sendRequest', () => {
    it('slug vide => toast erreur, pas d appel', async () => {
      await init();
      component.friendSlug.set('');
      await component.sendRequest();
      expect(friendSvc.sendRequest).not.toHaveBeenCalled();
      expect(toaster.error).toHaveBeenCalled();
    });

    it('slug invalide => toast erreur, pas d appel', async () => {
      validation.validSlug.and.returnValue(false);
      await init();
      component.friendSlug.set('bad slug');
      await component.sendRequest();
      expect(friendSvc.sendRequest).not.toHaveBeenCalled();
    });

    it('succès : toast, reset du champ et rechargement', async () => {
      await init();
      friendSvc.getFriends.calls.reset();
      component.friendSlug.set('newfriend');
      await component.sendRequest();
      expect(friendSvc.sendRequest).toHaveBeenCalledWith('newfriend');
      expect(toaster.success).toHaveBeenCalledWith('sent');
      expect(component.friendSlug()).toBe('');
      expect(friendSvc.getFriends).toHaveBeenCalled();
      expect(component.sendingRequest()).toBeFalse();
    });

    it('échec : toast erreur', async () => {
      friendSvc.sendRequest.and.returnValue(throwError(() => ({ error: { message: 'send-fail' } })));
      await init();
      component.friendSlug.set('newfriend');
      await component.sendRequest();
      expect(toaster.error).toHaveBeenCalledWith('send-fail');
      expect(component.sendingRequest()).toBeFalse();
    });
  });

  describe('actions sur demandes (executeAction)', () => {
    it('acceptRequest succès recharge', async () => {
      await init();
      friendSvc.getFriends.calls.reset();
      await component.acceptRequest('s');
      expect(friendSvc.acceptRequest).toHaveBeenCalledWith('s');
      expect(toaster.success).toHaveBeenCalled();
      expect(friendSvc.getFriends).toHaveBeenCalled();
    });

    it('rejectRequest / cancelRequest / removeFriend délèguent au service', async () => {
      await init();
      await component.rejectRequest('a');
      await component.cancelRequest('b');
      await component.removeFriend('c');
      expect(friendSvc.rejectRequest).toHaveBeenCalledWith('a');
      expect(friendSvc.cancelRequest).toHaveBeenCalledWith('b');
      expect(friendSvc.removeFriend).toHaveBeenCalledWith('c');
    });

    it('échec d action => toast générique', async () => {
      friendSvc.acceptRequest.and.returnValue(throwError(() => ({ error: { message: 'a-fail' } })));
      await init();
      await component.acceptRequest('s');
      expect(toaster.error).toHaveBeenCalledWith('a-fail');
    });
  });

  describe('messageFriend', () => {
    it('ouvre la conversation et navigue', async () => {
      await init();
      const navigate = spyOn(TestBed.inject(Router), 'navigate');
      await component.messageFriend(preview({ id: 7 }));
      expect(messaging.getOrCreateConversation).toHaveBeenCalledWith(7);
      expect(navigate).toHaveBeenCalledWith(['/', 'en', 'messages', 99]);
    });

    it('échec => toast', async () => {
      messaging.getOrCreateConversation.and.returnValue(
        throwError(() => ({ error: { message: 'conv-fail' } })),
      );
      await init();
      await component.messageFriend(preview());
      expect(toaster.error).toHaveBeenCalledWith('conv-fail');
    });
  });

  describe('helpers', () => {
    it('getSenderSlug / getGetterSlug retournent le slug ou vide', async () => {
      await init();
      expect(component.getSenderSlug(request())).toBe('sender');
      expect(component.getGetterSlug(request())).toBe('getter');
      expect(component.getSenderSlug({} as FriendRequestDto)).toBe('');
    });

    it('getDisplayName : username, sinon slug, sinon inconnu', async () => {
      await init();
      expect(component.getDisplayName(preview({ username: 'Bob' }))).toBe('Bob');
      expect(component.getDisplayName(preview({ username: '  ', slug: 'sl' }))).toBe('sl');
      expect(component.getDisplayName(undefined)).toBeTruthy();
    });
  });
});
