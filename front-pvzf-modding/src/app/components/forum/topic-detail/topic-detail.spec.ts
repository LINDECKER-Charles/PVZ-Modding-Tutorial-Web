import { TestBed } from '@angular/core/testing';
import { signal } from '@angular/core';
import { ActivatedRoute, Router, convertToParamMap } from '@angular/router';
import { of, throwError } from 'rxjs';

import { TopicDetailComponent } from './topic-detail';
import { TopicService } from '../../../services/request/forum/topic.service';
import { ModerationService } from '../../../services/request/moderation/moderation.service';
import { UserRequestService } from '../../../services/request/user/user-request.service';
import { AuthService } from '../../../services/request/auth.service';
import { SsrTransferWindow } from '../../../services/core/ssr-transfer-window';
import { ToastService } from '../../../services/toaster/toast.service';
import { MarkdownService } from '../../../services/forum/markdown.service';
import { LanguageService } from '../../../services/core/language';
import { commonTestProviders } from '../../../../testing/test-setup';
import { ServiceResult, ServiceResultData, TopicDetail, UserPreview, VoteResult } from '../../../models/forum/forum.model';
import { UserModel } from '../../../models/user/user.model';

function makeTopic(over: Partial<TopicDetail> = {}): TopicDetail {
  return {
    id: 5, slug: 'my-topic', title: 'My topic', type: 'question', status: 'published',
    bodyMarkdown: '# hi',
    author: { id: 1, username: 'Author', slug: 'author', role: 'USER' } as unknown as TopicDetail['author'],
    tags: [], snippets: [], reactions: [], viewCount: 0, score: 3, myVote: null,
    isPinned: false, isLocked: false, createdAt: '2026-01-01T00:00:00Z', language: 'en',
    ...over,
  };
}

describe('TopicDetailComponent (logic)', () => {
  let topicService: jasmine.SpyObj<TopicService>;
  let moderation: jasmine.SpyObj<ModerationService>;
  let userRequest: jasmine.SpyObj<UserRequestService>;
  let toaster: jasmine.SpyObj<ToastService>;
  let router: jasmine.SpyObj<Router>;
  let auth: {
    logged: ReturnType<typeof signal<boolean>>;
    admin: ReturnType<typeof signal<boolean>>;
    moderator: ReturnType<typeof signal<boolean>>;
    ready: ReturnType<typeof signal<boolean>>;
  };
  /** Fenêtre du cache de transfert SSR (réponses anonymes) : fermée par défaut. */
  let ssrWindowOpen = false;

    function build(opts: { topic?: Partial<TopicDetail> } = {}): TopicDetailComponent {
    topicService = jasmine.createSpyObj<TopicService>('TopicService', [
      'getBySlug', 'vote', 'toggleSave', 'report', 'publish', 'delete', 'pin', 'lock',
    ]);
    topicService.getBySlug.and.returnValue(of(makeTopic(opts.topic)));
    topicService.vote.and.returnValue(of({ data: { score: 4, myVote: 1 } } as unknown as ServiceResultData<VoteResult>));
    topicService.toggleSave.and.returnValue(of({ data: { isSaved: true } } as ServiceResultData<{ isSaved: boolean }>));
    topicService.report.and.returnValue(of({} as ServiceResult));
    topicService.publish.and.returnValue(of({} as ServiceResult));
    topicService.delete.and.returnValue(of({} as ServiceResult));
    topicService.pin.and.returnValue(of({} as ServiceResult));
    topicService.lock.and.returnValue(of({} as ServiceResult));

    moderation = jasmine.createSpyObj<ModerationService>('ModerationService', ['hideTopic', 'unhideTopic']);
    moderation.hideTopic.and.returnValue(of({} as ServiceResult));
    moderation.unhideTopic.and.returnValue(of({} as ServiceResult));

    userRequest = jasmine.createSpyObj<UserRequestService>('UserRequestService', ['getUser']);
    userRequest.getUser.and.returnValue(of({ slug: 'viewer' } as unknown as UserModel));

    toaster = jasmine.createSpyObj<ToastService>('ToastService', ['success', 'error']);
    router = jasmine.createSpyObj<Router>('Router', ['navigate'], { url: '/en/forum/my-topic' });
    router.navigate.and.resolveTo(true);

    auth = { logged: signal(true), admin: signal(false), moderator: signal(false), ready: signal(true) };

    TestBed.configureTestingModule({
      imports: [TopicDetailComponent],
      providers: [
        ...commonTestProviders(),
        { provide: TopicService, useValue: topicService },
        { provide: ModerationService, useValue: moderation },
        { provide: UserRequestService, useValue: userRequest },
        { provide: ToastService, useValue: toaster },
        { provide: MarkdownService, useValue: { renderTrusted: (s: string) => `<p>${s ?? ''}</p>` } },
        { provide: LanguageService, useValue: { current: () => 'en' } },
        {
          provide: AuthService,
          useValue: {
            isLogged: () => auth.logged(),
            isAdmin: () => auth.admin(),
            isLoggedSignal: auth.logged,
            isModeratorSignal: auth.moderator,
            isModdeurSignal: signal(false),
            isReadySignal: auth.ready,
            isFrozenSignal: signal(false),
          },
        },
        { provide: SsrTransferWindow, useValue: { isOpen: () => ssrWindowOpen } },
        { provide: Router, useValue: router },
        { provide: ActivatedRoute, useValue: { snapshot: { paramMap: convertToParamMap({ slug: 'my-topic' }) } } },
      ],
    });

    return TestBed.createComponent(TopicDetailComponent).componentInstance;
  }

  afterEach(() => {
    ssrWindowOpen = false;
    TestBed.resetTestingModule();
  });

  // ===== init / load =====

  /** Rendu + effets (Angular appelle ngOnInit au premier passage), puis promesses en attente. */
  async function settle(): Promise<void> {
    TestBed.tick();
    await new Promise((resolve) => setTimeout(resolve));
    TestBed.tick();
    await new Promise((resolve) => setTimeout(resolve));
  }

  it('chargement direct servi par le rendu SSR anonyme : revalide en frais pour le lecteur connecté', async () => {
    ssrWindowOpen = true;
    const c = build();
    topicService.getBySlug.and.returnValues(
      of(makeTopic({ myVote: null, isSaved: false })),
      of(makeTopic({ myVote: 1, isSaved: true })),
    );
    await settle();

    expect(topicService.getBySlug.calls.allArgs()).toEqual([['my-topic', false], ['my-topic', true]]);
    expect(c['myVote']()).toBe(1);
    expect(c['saved']()).toBeTrue();
    expect(c['loading']()).toBeFalse();
  });

  it('session restaurée après le chargement : revalide une fois et résout la propriété', async () => {
    const c = build({ topic: { author: { slug: 'viewer' } as unknown as TopicDetail['author'] } });
    auth.logged.set(false);
    auth.ready.set(false);
    await settle();
    expect(userRequest.getUser).not.toHaveBeenCalled();
    expect(c['isOwner']()).toBeFalse();

    auth.logged.set(true);
    auth.ready.set(true);
    await settle();

    expect(topicService.getBySlug.calls.allArgs()).toEqual([['my-topic', false], ['my-topic', true]]);
    // Fiche + fil de commentaires rendu en enfant : chacun résout le slug du lecteur.
    expect(userRequest.getUser).toHaveBeenCalled();
    expect(c['isOwner']()).toBeTrue();
  });

  it('lecteur déjà connu hors fenêtre SSR : un seul chargement', async () => {
    build();
    await settle();
    expect(topicService.getBySlug).toHaveBeenCalledOnceWith('my-topic', false);
  });

  it('charge le topic et initialise vote/score/bookmark', async () => {
    const c = build({ topic: { score: 7, myVote: 1, isSaved: true } });
    await c.ngOnInit();
    expect(c['topic']()?.id).toBe(5);
    expect(c['score']()).toBe(7);
    expect(c['myVote']()).toBe(1);
    expect(c['saved']()).toBeTrue();
    expect(c['currentUserSlug']()).toBe('viewer');
    expect(c['loading']()).toBeFalse();
  });

  it('bookmark indisponible (isSaved absent) => saved null', async () => {
    const c = build();
    await c.ngOnInit();
    expect(c['saved']()).toBeNull();
    expect(c['canSave']()).toBeFalse();
  });

  it('404 marque notFound', async () => {
    const c = build();
    topicService.getBySlug.and.returnValue(throwError(() => ({ status: 404 })));
    await c.ngOnInit();
    expect(c['notFound']()).toBeTrue();
  });

  it('erreur non-404 toaste', async () => {
    const c = build();
    topicService.getBySlug.and.returnValue(throwError(() => ({ status: 500, error: { message: 'boom' } })));
    await c.ngOnInit();
    expect(c['notFound']()).toBeFalse();
    expect(toaster.error).toHaveBeenCalledWith('boom');
  });

  it('404 : pas de console.error (état attendu), notFound posé', async () => {
    const errorSpy = spyOn(console, 'error');
    const c = build();
    topicService.getBySlug.and.returnValue(throwError(() => ({ status: 404 })));
    await c.ngOnInit();
    expect(c['notFound']()).toBeTrue();
    expect(errorSpy).not.toHaveBeenCalled();
  });

  it('500 : console.error appelé', async () => {
    const errorSpy = spyOn(console, 'error');
    const c = build();
    topicService.getBySlug.and.returnValue(throwError(() => ({ status: 500 })));
    await c.ngOnInit();
    expect(errorSpy).toHaveBeenCalled();
  });

  // ===== computed =====

  it('bodyHtml et sortedSnippets', async () => {
    const c = build({ topic: { bodyMarkdown: 'x', snippets: [
      { id: 1, language: 'cs', code: 'b', order: 2 } as unknown as TopicDetail['snippets'][number],
      { id: 2, language: 'cs', code: 'a', order: 1 } as unknown as TopicDetail['snippets'][number],
    ] } });
    await c.ngOnInit();
    expect(c['bodyHtml']()).toBe('<p>x</p>');
    expect(c['sortedSnippets']().map((s: { order: number }) => s.order)).toEqual([1, 2]);
  });

  it('showVote / isResolved / isOwner / canManage / canPublish', async () => {
    const c = build({ topic: { type: 'question', acceptedAnswerId: 9, author: { slug: 'viewer' } as unknown as TopicDetail['author'], status: 'draft' } });
    await c.ngOnInit();
    expect(c['showVote']()).toBeTrue();
    expect(c['isResolved']()).toBeTrue();
    expect(c['isOwner']()).toBeTrue();
    expect(c['canManage']()).toBeTrue();
    expect(c['canPublish']()).toBeTrue();
  });

  it('canManage via admin même sans ownership', async () => {
    const c = build({ topic: { author: { slug: 'someone' } as unknown as TopicDetail['author'] } });
    await c.ngOnInit();
    expect(c['isOwner']()).toBeFalse();
    expect(c['canManage']()).toBeFalse();
    auth.admin.set(true);
    expect(c['canManage']()).toBeTrue();
  });

  it('showMemberActions caché pour le staff', async () => {
    const c = build();
    await c.ngOnInit();
    expect(c['showMemberActions']()).toBeTrue();
    auth.moderator.set(true);
    expect(c['showMemberActions']()).toBeFalse();
  });

  // ===== displayName =====

  it('displayName', () => {
    const c = build();
    expect(c['displayName'](null)).toBe('forum.topicDetail.unknownUser');
    expect(c['displayName']({ username: ' ', slug: 's' } as unknown as UserPreview)).toBe('s');
  });

  // ===== vote optimiste =====

  it('vote applique l état optimiste puis confirme par le back', async () => {
    const c = build();
    await c.ngOnInit(); // score 3, myVote null
    await c['vote'](1);
    expect(topicService.vote).toHaveBeenCalledWith(5, 1);
    expect(c['score']()).toBe(4);
    expect(c['myVote']()).toBe(1);
  });

  it('vote rollback en cas d erreur', async () => {
    const c = build();
    await c.ngOnInit();
    topicService.vote.and.returnValue(throwError(() => ({ error: { message: 'v-fail' } })));
    await c['vote'](1);
    expect(c['score']()).toBe(3);
    expect(c['myVote']()).toBeNull();
    expect(toaster.error).toHaveBeenCalledWith('v-fail');
  });

  it('vote redirige l anonyme vers login', async () => {
    const c = build();
    await c.ngOnInit();
    auth.logged.set(false);
    await c['vote'](1);
    expect(topicService.vote).not.toHaveBeenCalled();
    expect(router.navigate).toHaveBeenCalledWith(['/', 'en', 'login'], { queryParams: { redirect: '/en/forum/my-topic' } });
  });

  // ===== bookmark =====

  it('toggleSave no-op si endpoint indisponible', async () => {
    const c = build();
    await c.ngOnInit(); // saved null
    await c['toggleSave']();
    expect(topicService.toggleSave).not.toHaveBeenCalled();
  });

  it('toggleSave bascule et confirme', async () => {
    const c = build({ topic: { isSaved: false } });
    await c.ngOnInit();
    await c['toggleSave']();
    expect(topicService.toggleSave).toHaveBeenCalledWith(5, true);
    expect(c['saved']()).toBeTrue();
    expect(toaster.success).toHaveBeenCalled();
  });

  it('toggleSave rollback en erreur', async () => {
    const c = build({ topic: { isSaved: false } });
    await c.ngOnInit();
    topicService.toggleSave.and.returnValue(throwError(() => ({ error: { message: 's-fail' } })));
    await c['toggleSave']();
    expect(c['saved']()).toBeFalse();
    expect(toaster.error).toHaveBeenCalledWith('s-fail');
  });

  // ===== signalement =====

  it('openReport ouvre la modale (connecté) sinon redirige', async () => {
    const c = build();
    await c.ngOnInit();
    c['openReport']();
    expect(c['reportModalOpen']()).toBeTrue();
    c['cancelReport']();
    expect(c['reportModalOpen']()).toBeFalse();
    auth.logged.set(false);
    c['openReport']();
    expect(router.navigate).toHaveBeenCalled();
  });

  it('confirmReport signale puis ferme la modale', async () => {
    const c = build();
    await c.ngOnInit();
    await c['confirmReport']('abuse');
    expect(topicService.report).toHaveBeenCalledWith(5, 'abuse');
    expect(c['reportModalOpen']()).toBeFalse();
    expect(toaster.success).toHaveBeenCalled();
  });

  // ===== actions admin/modération =====

  it('publish publie et recharge', async () => {
    const c = build({ topic: { status: 'draft', author: { slug: 'viewer' } as unknown as TopicDetail['author'] } });
    await c.ngOnInit();
    topicService.getBySlug.calls.reset();
    await c['publish']();
    expect(topicService.publish).toHaveBeenCalledWith(5);
    expect(topicService.getBySlug).toHaveBeenCalled();
  });

  it('remove supprime puis navigue vers le forum', async () => {
    const c = build();
    await c.ngOnInit();
    await c['remove']();
    expect(topicService.delete).toHaveBeenCalledWith(5);
    expect(router.navigate).toHaveBeenCalledWith(['/', 'en', 'forum']);
  });

  it('togglePin / toggleLock inversent l état', async () => {
    const c = build({ topic: { isPinned: false, isLocked: true } });
    await c.ngOnInit();
    await c['togglePin']();
    expect(topicService.pin).toHaveBeenCalledWith(5, true);
    await c['toggleLock']();
    expect(topicService.lock).toHaveBeenCalledWith(5, false);
  });

  it('run remonte l erreur via le toaster', async () => {
    const c = build();
    await c.ngOnInit();
    topicService.publish.and.returnValue(throwError(() => ({ error: { message: 'pub-fail' } })));
    await c['publish']();
    expect(toaster.error).toHaveBeenCalledWith('pub-fail');
    expect(c['mutating']()).toBeFalse();
  });

  // ===== masquage =====

  it('toggleHide ouvre la modale quand non masqué', async () => {
    const c = build();
    await c.ngOnInit();
    c['toggleHide']();
    expect(c['hideModalOpen']()).toBeTrue();
    c['cancelHide']();
    expect(c['hideModalOpen']()).toBeFalse();
  });

  it('toggleHide réaffiche immédiatement quand masqué', async () => {
    const c = build({ topic: { isHidden: true } });
    await c.ngOnInit();
    c['toggleHide']();
    await Promise.resolve();
    expect(moderation.unhideTopic).toHaveBeenCalledWith(5);
  });

  it('confirmHide masque puis ferme la modale', async () => {
    const c = build();
    await c.ngOnInit();
    c['hideModalOpen'].set(true);
    await c['confirmHide']('spam');
    expect(moderation.hideTopic).toHaveBeenCalledWith(5, 'spam');
    expect(c['hideModalOpen']()).toBeFalse();
  });

  // ===== copie snippet =====

  it('copySnippet écrit dans le presse-papiers et fixe le feedback', async () => {
    const c = build();
    await c.ngOnInit();
    const writeText = jasmine.createSpy('writeText').and.resolveTo(undefined);
    const original = (navigator as { clipboard?: Clipboard }).clipboard;
    Object.defineProperty(navigator, 'clipboard', { value: { writeText }, configurable: true });
    await c['copySnippet']('code', 9, 'f.cs');
    expect(writeText).toHaveBeenCalledWith('code');
    expect(c['copiedId']()).toBe(9);
    Object.defineProperty(navigator, 'clipboard', { value: original, configurable: true });
  });

  it('copySnippet sans clipboard toaste une erreur', async () => {
    const c = build();
    await c.ngOnInit();
    const original = (navigator as { clipboard?: Clipboard }).clipboard;
    Object.defineProperty(navigator, 'clipboard', { value: undefined, configurable: true });
    await c['copySnippet']('code', 9);
    expect(toaster.error).toHaveBeenCalled();
    Object.defineProperty(navigator, 'clipboard', { value: original, configurable: true });
  });
});
