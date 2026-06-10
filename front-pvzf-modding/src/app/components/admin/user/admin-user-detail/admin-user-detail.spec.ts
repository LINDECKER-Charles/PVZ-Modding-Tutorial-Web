import { TestBed } from '@angular/core/testing';
import { PLATFORM_ID } from '@angular/core';
import { ActivatedRoute, Router, convertToParamMap } from '@angular/router';
import { of, throwError } from 'rxjs';

import { AdminUserDetail } from './admin-user-detail';
import { AdminRequest } from '../../../../services/request/admin/admin-request';
import { ModerationService } from '../../../../services/request/moderation/moderation.service';
import { AuthService } from '../../../../services/request/auth.service';
import { LanguageService } from '../../../../services/core/language';
import { commonTestProviders } from '../../../../../testing/test-setup';
import { Roles } from '../../../../models/user/roles';
import { UserModel } from '../../../../models/user/user.model';
import { UserContentItem, UserContentPage } from '../../../../models/admin/admin-user-content.model';
import {
  AdminUserConversationItem,
  AdminConversationMessageItem,
  AdminUserMediaItem,
  AdminUserMediaPage,
} from '../../../../models/admin/admin-moderation.model';
import { AuditLogPage } from '../../../../models/audit/audit-log.model';
import { PagedResult } from '../../../../models/interface/paged';
import { ServiceResult } from '../../../../models/user/friend.model';

function makeUser(over: Partial<UserModel> = {}): UserModel {
  return {
    id: 42,
    email: 'target@pvz.test',
    username: 'target',
    role: Roles.User,
    ...over,
  } as UserModel;
}

function makeContent(over: Partial<UserContentItem> = {}): UserContentItem {
  return {
    type: 'topic',
    id: 1,
    title: 'Topic',
    excerpt: 'excerpt',
    createdAt: '2026-01-01T00:00:00Z',
    isDeleted: false,
    topicSlug: 'topic-slug',
    ...over,
  };
}

function makeConversation(over: Partial<AdminUserConversationItem> = {}): AdminUserConversationItem {
  return {
    conversationId: 7,
    otherParticipantId: 99,
    otherParticipantUsername: 'other',
    otherParticipantSlug: 'other',
    lastMessageBody: 'hi',
    lastMessageAt: '2026-01-01T00:00:00Z',
    messageCount: 3,
    ...over,
  };
}

function makeConvoMessage(over: Partial<AdminConversationMessageItem> = {}): AdminConversationMessageItem {
  return {
    id: 1,
    senderId: 42,
    type: 'text',
    body: 'hi',
    createdAt: '2026-01-01T00:00:00Z',
    ...over,
  };
}

function makeMedia(over: Partial<AdminUserMediaItem> = {}): AdminUserMediaItem {
  return {
    source: 'forum',
    url: 'http://img/1.png',
    createdAt: '2026-01-01T00:00:00Z',
    resourceLink: 'topic-slug',
    ...over,
  };
}

describe('AdminUserDetail (logic)', () => {
  let admin: jasmine.SpyObj<AdminRequest>;
  let moderation: jasmine.SpyObj<ModerationService>;
  let router: jasmine.SpyObj<Router>;
  let actorRole: string;

  function build(opts: { browser?: boolean; email?: string | null } = {}): AdminUserDetail {
    const { browser = false, email = 'target@pvz.test' } = opts;

    admin = jasmine.createSpyObj<AdminRequest>('AdminRequest', [
      'getUser', 'getUserPdp', 'getAuditLogs', 'banUser', 'updateUserRole', 'deleteUser',
      'getUserContent', 'deleteContent', 'getUserConversations', 'getConversationMessages', 'getUserMedia',
    ]);
    admin.getUser.and.returnValue(of(makeUser()));
    admin.getUserPdp.and.returnValue(of(null as unknown as Blob));
    admin.getAuditLogs.and.returnValue(of({ entries: [], total: 0 } as unknown as AuditLogPage));
    admin.banUser.and.returnValue(of({} as { message: string; role: string }));
    admin.updateUserRole.and.returnValue(of({ role: Roles.Moddeur } as { message: string; role: string }));
    admin.deleteUser.and.returnValue(of({} as UserModel));
    admin.getUserContent.and.returnValue(of({ items: [makeContent()], total: 1 } as unknown as UserContentPage));
    admin.deleteContent.and.returnValue(of(void 0));
    admin.getUserConversations.and.returnValue(of({ items: [makeConversation()], total: 1 } as unknown as PagedResult<AdminUserConversationItem>));
    admin.getConversationMessages.and.returnValue(of({ items: [makeConvoMessage()], total: 1 } as unknown as PagedResult<AdminConversationMessageItem>));
    admin.getUserMedia.and.returnValue(of({ items: [makeMedia()], total: 1 } as unknown as AdminUserMediaPage));

    moderation = jasmine.createSpyObj<ModerationService>('ModerationService', ['freezeUser', 'unfreezeUser']);
    moderation.freezeUser.and.returnValue(of({} as ServiceResult));
    moderation.unfreezeUser.and.returnValue(of({} as ServiceResult));

    router = jasmine.createSpyObj<Router>('Router', ['navigate']);

    actorRole = Roles.Admin;

    TestBed.configureTestingModule({
      imports: [AdminUserDetail],
      providers: [
        ...commonTestProviders(),
        { provide: AdminRequest, useValue: admin },
        { provide: ModerationService, useValue: moderation },
        {
          provide: AuthService,
          useValue: {
            getUser: () => ({ role: actorRole }),
            isModeratorSignal: () => true,
          },
        },
        { provide: LanguageService, useValue: { current: () => 'en' } },
        { provide: PLATFORM_ID, useValue: browser ? 'browser' : 'server' },
        {
          provide: ActivatedRoute,
          useValue: { snapshot: { paramMap: convertToParamMap(email ? { email } : {}) } },
        },
        { provide: Router, useValue: router },
      ],
    });

    const fixture = TestBed.createComponent(AdminUserDetail);
    return fixture.componentInstance;
  }

  afterEach(() => TestBed.resetTestingModule());

  // ===== ngOnInit / SSR =====

  it('ne déclenche aucune requête côté serveur (SSR no-op)', () => {
    const c = build({ browser: false });
    c.ngOnInit();
    expect(admin.getUser).not.toHaveBeenCalled();
    expect(c.loading()).toBeTrue();
  });

  it('positionne une erreur si l email de route est absent', () => {
    const c = build({ browser: true, email: null });
    c.ngOnInit();
    expect(c.error()).toBeTruthy();
    expect(c.loading()).toBeFalse();
    expect(admin.getUser).not.toHaveBeenCalled();
  });

  it('charge l utilisateur et ses logs récents au démarrage navigateur', () => {
    const c = build({ browser: true });
    c.ngOnInit();
    expect(admin.getUser).toHaveBeenCalledWith('target@pvz.test');
    expect(c.user()?.id).toBe(42);
    expect(c.loading()).toBeFalse();
    expect(admin.getAuditLogs).toHaveBeenCalledWith({ userId: 42, limit: 20 });
  });

  it('remonte l erreur de chargement du profil', () => {
    const c = build({ browser: true });
    admin.getUser.and.returnValue(throwError(() => ({ error: { message: 'boom' } })));
    c.ngOnInit();
    expect(c.error()).toBe('boom');
    expect(c.loading()).toBeFalse();
  });

  it('signale une erreur de logs sans casser le profil', () => {
    const c = build({ browser: true });
    admin.getAuditLogs.and.returnValue(throwError(() => ({})));
    c.ngOnInit();
    expect(c.logsError()).toBeTruthy();
    expect(c.logsLoading()).toBeFalse();
    expect(c.recentActions()).toEqual([]);
  });

  // ===== computed rôle / autorisations =====

  it('expose les drapeaux de rôle de la cible', () => {
    const c = build();
    c.user.set(makeUser({ role: Roles.Moderateur }));
    expect(c.isTargetModerator()).toBeTrue();
    expect(c.isTargetUser()).toBeFalse();
    c.user.set(makeUser({ role: Roles.Banned }));
    expect(c.isTargetFrozen()).toBeTrue();
    c.user.set(makeUser({ role: Roles.Admin }));
    expect(c.isTargetAdmin()).toBeTrue();
    c.user.set(makeUser({ role: Roles.Moddeur }));
    expect(c.isTargetModder()).toBeTrue();
  });

  it('canModerate suit la hiérarchie (ADMIN > USER, mais pas ADMIN sur ADMIN)', () => {
    const c = build();
    c.user.set(makeUser({ role: Roles.User }));
    expect(c.canModerate()).toBeTrue();
    c.user.set(makeUser({ role: Roles.Admin }));
    expect(c.canModerate()).toBeFalse();
  });

  it('canGrantRole exige un surclassement strict du rôle accordé', () => {
    const c = build();
    c.user.set(makeUser({ role: Roles.User }));
    expect(c.canGrantRole(Roles.Moddeur)).toBeTrue();
    expect(c.canGrantRole(Roles.Admin)).toBeFalse(); // actor ADMIN ne peut pas accorder ADMIN
  });

  // ===== statusClass =====

  it('mappe statusClass sur les paliers HTTP', () => {
    const c = build();
    expect(c.statusClass(null)).toBe('status-pill-off');
    expect(c.statusClass(undefined)).toBe('status-pill-off');
    expect(c.statusClass(503)).toBe('status-pill-danger');
    expect(c.statusClass(404)).toBe('status-pill-warning');
    expect(c.statusClass(200)).toBe('');
  });

  // ===== ban / role / delete =====

  it('banUser met à jour le rôle local en BANNED', () => {
    const c = build();
    c.user.set(makeUser({ role: Roles.User }));
    c.banUnban(true);
    expect(admin.banUser).toHaveBeenCalledWith('target@pvz.test', true);
    expect(c.user()?.role).toBe(Roles.Banned);
  });

  it('banUser est bloqué si l acteur ne surclasse pas la cible', () => {
    const c = build();
    c.user.set(makeUser({ role: Roles.Admin }));
    c.banUnban(true);
    expect(admin.banUser).not.toHaveBeenCalled();
  });

  it('banUser remonte l erreur API', () => {
    const c = build();
    c.user.set(makeUser({ role: Roles.User }));
    admin.banUser.and.returnValue(throwError(() => ({ error: { message: 'nope' } })));
    c.banUnban(true);
    expect(c.error()).toBe('nope');
  });

  it('changeRole demande confirmation puis applique le rôle renvoyé', () => {
    const c = build();
    spyOn(window, 'confirm').and.returnValue(true);
    c.user.set(makeUser({ role: Roles.User }));
    c.changeRole(Roles.Moddeur);
    expect(admin.updateUserRole).toHaveBeenCalledWith('target@pvz.test', Roles.Moddeur);
    expect(c.user()?.role).toBe(Roles.Moddeur);
  });

  it('changeRole annulé par l utilisateur ne fait aucune requête', () => {
    const c = build();
    spyOn(window, 'confirm').and.returnValue(false);
    c.user.set(makeUser({ role: Roles.User }));
    c.changeRole(Roles.Moddeur);
    expect(admin.updateUserRole).not.toHaveBeenCalled();
  });

  it('changeRole refuse SUPER_ADMIN et les rôles non accordables', () => {
    const c = build();
    c.user.set(makeUser({ role: Roles.User }));
    c.changeRole(Roles.SuperAdmin);
    expect(admin.updateUserRole).not.toHaveBeenCalled();
  });

  it('delete confirme puis navigue vers la liste admin', () => {
    const c = build();
    spyOn(window, 'confirm').and.returnValue(true);
    c.user.set(makeUser({ role: Roles.User }));
    c.delete();
    expect(admin.deleteUser).toHaveBeenCalledWith('target@pvz.test');
    expect(router.navigate).toHaveBeenCalledWith(['/', 'en', 'admin', 'users']);
  });

  it('delete annulé ne supprime pas', () => {
    const c = build();
    spyOn(window, 'confirm').and.returnValue(false);
    c.user.set(makeUser({ role: Roles.User }));
    c.delete();
    expect(admin.deleteUser).not.toHaveBeenCalled();
  });

  // ===== gel / dégel =====

  it('openFreezeModal ouvre la modale seulement si canModerate', () => {
    const c = build();
    c.user.set(makeUser({ role: Roles.Admin }));
    c.openFreezeModal();
    expect(c.freezeModalOpen()).toBeFalse();
    c.user.set(makeUser({ role: Roles.User }));
    c.openFreezeModal();
    expect(c.freezeModalOpen()).toBeTrue();
    c.cancelFreeze();
    expect(c.freezeModalOpen()).toBeFalse();
  });

  it('confirmFreeze gèle la cible (BANNED + raison) et ferme la modale', () => {
    const c = build();
    c.user.set(makeUser({ role: Roles.User }));
    c.confirmFreeze('spam');
    expect(moderation.freezeUser).toHaveBeenCalledWith(42, 'spam');
    expect(c.user()?.role).toBe(Roles.Banned);
    expect(c.user()?.frozenReason).toBe('spam');
    expect(c.user()?.previousRole).toBe(Roles.User);
    expect(c.freezing()).toBeFalse();
    expect(c.freezeModalOpen()).toBeFalse();
  });

  it('unfreeze restaure le rôle précédent', () => {
    const c = build();
    c.user.set(makeUser({ role: Roles.Banned, previousRole: Roles.Moddeur } as Partial<UserModel>));
    c.unfreeze();
    expect(moderation.unfreezeUser).toHaveBeenCalledWith(42);
    expect(c.user()?.role).toBe(Roles.Moddeur);
    expect(c.user()?.frozenReason).toBeNull();
  });

  it('unfreeze ignoré si la cible n est pas gelée', () => {
    const c = build();
    c.user.set(makeUser({ role: Roles.User }));
    c.unfreeze();
    expect(moderation.unfreezeUser).not.toHaveBeenCalled();
  });

  // ===== onglets / chargement paresseux =====

  it('selectTab déclenche le chargement paresseux une seule fois par onglet', () => {
    const c = build();
    c.user.set(makeUser());
    c.selectTab('content');
    c.selectTab('messages');
    c.selectTab('media');
    expect(admin.getUserContent).toHaveBeenCalledTimes(1);
    expect(admin.getUserConversations).toHaveBeenCalledTimes(1);
    expect(admin.getUserMedia).toHaveBeenCalledTimes(1);
    // re-sélection de l onglet courant : aucun rechargement
    c.selectTab('media');
    c.selectTab('content');
    expect(admin.getUserContent).toHaveBeenCalledTimes(1);
  });

  it('selectTab ne charge rien sans utilisateur résolu', () => {
    const c = build();
    c.selectTab('content');
    expect(admin.getUserContent).not.toHaveBeenCalled();
  });

  it('selectTab(activity) ne déclenche aucun appel (réutilise recentActions)', () => {
    const c = build();
    c.user.set(makeUser());
    c.selectTab('activity');
    expect(c.activeTab()).toBe('activity');
    expect(admin.getUserContent).not.toHaveBeenCalled();
    expect(admin.getUserConversations).not.toHaveBeenCalled();
    expect(admin.getUserMedia).not.toHaveBeenCalled();
  });

  // ===== Helpers d'affichage / mapping charte =====

  it('rolePillClass mappe les rôles sur les pills de la charte', () => {
    const c = build();
    expect(c.rolePillClass(Roles.Admin)).toBe('role-admin');
    expect(c.rolePillClass(Roles.SuperAdmin)).toBe('role-admin');
    expect(c.rolePillClass(Roles.Moddeur)).toBe('role-moddeur');
    expect(c.rolePillClass(Roles.Moderateur)).toBe('role-moddeur');
    expect(c.rolePillClass(Roles.User)).toBe('role-user');
  });

  it('statusPillClass distingue banni et actif', () => {
    const c = build();
    expect(c.statusPillClass(Roles.Banned)).toBe('st-banned');
    expect(c.statusPillClass(Roles.User)).toBe('st-active');
  });

  it('methodClass préfixe la méthode (GET par défaut)', () => {
    const c = build();
    expect(c.methodClass('post')).toBe('m-POST');
    expect(c.methodClass(null)).toBe('m-GET');
    expect(c.methodClass(undefined)).toBe('m-GET');
  });

  it('initial produit le monogramme', () => {
    const c = build();
    expect(c.initial(makeUser({ username: 'bob' }))).toBe('B');
  });

  it('extra lit défensivement les champs d affichage hors UserModel', () => {
    const c = build();
    c.user.set(makeUser({ language: 'fr', createdAt: '2026-01-01T00:00:00Z' } as Partial<UserModel>));
    expect(c.extra('language')).toBe('fr');
    expect(c.extra('createdAt')).toBe('2026-01-01T00:00:00Z');
    expect(c.extra('lastActivity')).toBeNull();
    c.user.set(null);
    expect(c.extra('language')).toBeNull();
  });

  // ===== contenu : pagination + suppression =====

  it('itemKey et contentLinkFor produisent clé et lien forum', () => {
    const c = build();
    const topic = makeContent({ type: 'topic', id: 5, topicSlug: 's' });
    expect(c.itemKey(topic)).toBe('topic:5');
    expect(c.contentLinkFor(topic)).toEqual(['/', 'en', 'forum', 's']);
    expect(c.contentLinkFor(makeContent({ topicSlug: null }))).toBeNull();
  });

  it('computeds de pagination contenu', () => {
    const c = build();
    c.contentTotal.set(0);
    expect(c.contentRangeFrom()).toBe(0);
    expect(c.contentTotalPages()).toBe(1);
    c.contentTotal.set(45);
    c.contentPage.set(2);
    expect(c.contentTotalPages()).toBe(3);
    expect(c.contentRangeFrom()).toBe(21);
    expect(c.contentRangeTo()).toBe(40);
  });

  it('goToContentPage borne la page et recharge', () => {
    const c = build();
    admin.getUserContent.and.returnValue(of({ items: [], total: 45 } as unknown as UserContentPage));
    c.user.set(makeUser());
    c.contentTotal.set(45);
    c.nextContent(); // page 1 -> 2
    expect(admin.getUserContent).toHaveBeenCalledWith(42, 2, 20);
    c.goToContentPage(99); // borné à totalPages = 3
    expect(c.contentPage()).toBe(3);
  });

  it('requestDelete / cancelDelete pilotent pendingDeleteKey', () => {
    const c = build();
    c.user.set(makeUser({ role: Roles.User }));
    const item = makeContent({ id: 9 });
    c.requestDelete(item);
    expect(c.pendingDeleteKey()).toBe('topic:9');
    c.cancelDelete();
    expect(c.pendingDeleteKey()).toBeNull();
  });

  it('requestDelete ignoré si item déjà supprimé ou non modérable', () => {
    const c = build();
    c.user.set(makeUser({ role: Roles.User }));
    c.requestDelete(makeContent({ isDeleted: true }));
    expect(c.pendingDeleteKey()).toBeNull();
  });

  it('confirmDelete marque l item supprimé et réinitialise les clés', () => {
    const c = build();
    c.user.set(makeUser({ role: Roles.User }));
    const item = makeContent({ type: 'comment', id: 3 });
    c.content.set([item]);
    c.confirmDelete(item);
    expect(admin.deleteContent).toHaveBeenCalledWith('comment', 3);
    expect(c.content()[0].isDeleted).toBeTrue();
    expect(c.deletingKey()).toBeNull();
    expect(c.pendingDeleteKey()).toBeNull();
  });

  it('confirmDelete remonte une erreur de suppression', () => {
    const c = build();
    c.user.set(makeUser({ role: Roles.User }));
    const item = makeContent();
    c.content.set([item]);
    admin.deleteContent.and.returnValue(throwError(() => ({ error: { message: 'del-fail' } })));
    c.confirmDelete(item);
    expect(c.contentError()).toBe('del-fail');
  });

  // ===== conversations =====

  it('loadConversations alimente la liste et le total', () => {
    const c = build();
    c.user.set(makeUser());
    c.selectTab('messages');
    expect(c.conversations().length).toBe(1);
    expect(c.conversationsTotal()).toBe(1);
    expect(c.conversationsLoaded()).toBeTrue();
  });

  it('conversations : erreur de chargement', () => {
    const c = build();
    c.user.set(makeUser());
    admin.getUserConversations.and.returnValue(throwError(() => ({})));
    c.selectTab('messages');
    expect(c.conversationsError()).toBeTruthy();
  });

  it('openConversation charge les messages et isOwnMessage oriente la bulle', () => {
    const c = build();
    c.user.set(makeUser());
    const convo = makeConversation();
    c.openConversation(convo);
    expect(c.selectedConversation()).toBe(convo);
    expect(admin.getConversationMessages).toHaveBeenCalledWith(42, 7, 1, 30);
    expect(c.convoMessages().length).toBe(1);
    expect(c.isOwnMessage(makeConvoMessage({ senderId: 42 }))).toBeTrue();
    expect(c.isOwnMessage(makeConvoMessage({ senderId: 99 }))).toBeFalse();
  });

  it('closeConversation réinitialise le panneau détail', () => {
    const c = build();
    c.user.set(makeUser());
    c.openConversation(makeConversation());
    c.closeConversation();
    expect(c.selectedConversation()).toBeNull();
    expect(c.convoMessages()).toEqual([]);
  });

  it('goToConvoMessagesPage borne et ignore la page courante', () => {
    const c = build();
    c.user.set(makeUser());
    c.openConversation(makeConversation());
    admin.getConversationMessages.calls.reset();
    c.goToConvoMessagesPage(1); // déjà page 1
    expect(admin.getConversationMessages).not.toHaveBeenCalled();
    c.convoMessagesTotal.set(90);
    c.nextConvoMessages();
    expect(c.convoMessagesPage()).toBe(2);
  });

  // ===== médias =====

  it('mediaLinkFor route selon la source', () => {
    const c = build();
    expect(c.mediaLinkFor(makeMedia({ source: 'forum', resourceLink: 's' }))).toEqual(['/', 'en', 'forum', 's']);
    expect(c.mediaLinkFor(makeMedia({ source: 'tutorial', resourceLink: 'l' }))).toEqual(['/', 'en', 'tutorial', 'lecon', 'l']);
    expect(c.mediaLinkFor(makeMedia({ source: 'avatar', resourceLink: 'x' }))).toBeNull();
    expect(c.mediaLinkFor(makeMedia({ resourceLink: null }))).toBeNull();
  });

  it('loadMedia alimente la galerie', () => {
    const c = build();
    c.user.set(makeUser());
    c.selectTab('media');
    expect(c.media().length).toBe(1);
    expect(c.mediaTotal()).toBe(1);
    expect(c.mediaLoaded()).toBeTrue();
  });

  // ===== extractError =====

  it('extractError concatène missingCards / missingCardIds', () => {
    const c = build();
    c.user.set(makeUser({ role: Roles.User }));
    admin.banUser.and.returnValue(throwError(() => ({ error: { message: 'm', missingCards: ['A', 'B'] } })));
    c.banUnban(true);
    expect(c.error()).toBe('m (A, B)');

    admin.banUser.and.returnValue(throwError(() => ({ error: { message: 'm', missingCardIds: [1, 2] } })));
    c.banUnban(true);
    expect(c.error()).toBe('m (IDs: 1, 2)');
  });
});
