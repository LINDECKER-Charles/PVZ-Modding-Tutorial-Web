import { TestBed } from '@angular/core/testing';
import { signal } from '@angular/core';
import { ActivatedRoute, Router, convertToParamMap } from '@angular/router';
import { of, throwError } from 'rxjs';

import { TopicDetailComponent } from './topic-detail';
import { TopicService } from '../../../services/request/forum/topic.service';
import { ModerationService } from '../../../services/request/moderation/moderation.service';
import { UserRequestService } from '../../../services/request/user/user-request.service';
import { AuthService } from '../../../services/request/auth.service';
import { ToastService } from '../../../services/toaster/toast.service';
import { MarkdownService } from '../../../services/forum/markdown.service';
import { LanguageService } from '../../../services/core/language';
import { commonTestProviders } from '../../../../testing/test-setup';
import { TopicDetail } from '../../../models/forum/forum.model';

function makeTopic(over: Partial<TopicDetail> = {}): TopicDetail {
  return {
    id: 5, slug: 'my-topic', title: 'My topic', type: 'question', status: 'published',
    bodyMarkdown: '# hi',
    author: { id: 1, username: 'Author', slug: 'author', role: 'USER' } as any,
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
  };

  const m = (c: TopicDetailComponent) => c as any;

  function build(opts: { topic?: Partial<TopicDetail> } = {}): TopicDetailComponent {
    topicService = jasmine.createSpyObj<TopicService>('TopicService', [
      'getBySlug', 'vote', 'toggleSave', 'report', 'publish', 'delete', 'pin', 'lock',
    ]);
    topicService.getBySlug.and.returnValue(of(makeTopic(opts.topic)));
    topicService.vote.and.returnValue(of({ data: { score: 4, myVote: 1 } } as any));
    topicService.toggleSave.and.returnValue(of({ data: { isSaved: true } } as any));
    topicService.report.and.returnValue(of({} as any));
    topicService.publish.and.returnValue(of({} as any));
    topicService.delete.and.returnValue(of({} as any));
    topicService.pin.and.returnValue(of({} as any));
    topicService.lock.and.returnValue(of({} as any));

    moderation = jasmine.createSpyObj<ModerationService>('ModerationService', ['hideTopic', 'unhideTopic']);
    moderation.hideTopic.and.returnValue(of({} as any));
    moderation.unhideTopic.and.returnValue(of({} as any));

    userRequest = jasmine.createSpyObj<UserRequestService>('UserRequestService', ['getUser']);
    userRequest.getUser.and.returnValue(of({ slug: 'viewer' } as any));

    toaster = jasmine.createSpyObj<ToastService>('ToastService', ['success', 'error']);
    router = jasmine.createSpyObj<Router>('Router', ['navigate'], { url: '/en/forum/my-topic' });
    router.navigate.and.resolveTo(true);

    auth = { logged: signal(true), admin: signal(false), moderator: signal(false) };

    TestBed.configureTestingModule({
      imports: [TopicDetailComponent],
      providers: [
        ...commonTestProviders(),
        { provide: TopicService, useValue: topicService },
        { provide: ModerationService, useValue: moderation },
        { provide: UserRequestService, useValue: userRequest },
        { provide: ToastService, useValue: toaster },
        { provide: MarkdownService, useValue: { render: (s: string) => `<p>${s ?? ''}</p>` } },
        { provide: LanguageService, useValue: { current: () => 'en' } },
        {
          provide: AuthService,
          useValue: {
            isLogged: () => auth.logged(),
            isAdmin: () => auth.admin(),
            isLoggedSignal: auth.logged,
            isModeratorSignal: auth.moderator,
          },
        },
        { provide: Router, useValue: router },
        { provide: ActivatedRoute, useValue: { snapshot: { paramMap: convertToParamMap({ slug: 'my-topic' }) } } },
      ],
    });

    return TestBed.createComponent(TopicDetailComponent).componentInstance;
  }

  afterEach(() => TestBed.resetTestingModule());

  // ===== init / load =====

  it('charge le topic et initialise vote/score/bookmark', async () => {
    const c = build({ topic: { score: 7, myVote: 1, isSaved: true } });
    await c.ngOnInit();
    expect(m(c).topic()?.id).toBe(5);
    expect(m(c).score()).toBe(7);
    expect(m(c).myVote()).toBe(1);
    expect(m(c).saved()).toBeTrue();
    expect(m(c).currentUserSlug()).toBe('viewer');
    expect(m(c).loading()).toBeFalse();
  });

  it('bookmark indisponible (isSaved absent) => saved null', async () => {
    const c = build();
    await c.ngOnInit();
    expect(m(c).saved()).toBeNull();
    expect(m(c).canSave()).toBeFalse();
  });

  it('404 marque notFound', async () => {
    const c = build();
    topicService.getBySlug.and.returnValue(throwError(() => ({ status: 404 })));
    await c.ngOnInit();
    expect(m(c).notFound()).toBeTrue();
  });

  it('erreur non-404 toaste', async () => {
    const c = build();
    topicService.getBySlug.and.returnValue(throwError(() => ({ status: 500, error: { message: 'boom' } })));
    await c.ngOnInit();
    expect(m(c).notFound()).toBeFalse();
    expect(toaster.error).toHaveBeenCalledWith('boom');
  });

  // ===== computed =====

  it('bodyHtml et sortedSnippets', async () => {
    const c = build({ topic: { bodyMarkdown: 'x', snippets: [
      { id: 1, language: 'cs', code: 'b', order: 2 } as any,
      { id: 2, language: 'cs', code: 'a', order: 1 } as any,
    ] } });
    await c.ngOnInit();
    expect(m(c).bodyHtml()).toBe('<p>x</p>');
    expect(m(c).sortedSnippets().map((s: any) => s.order)).toEqual([1, 2]);
  });

  it('showVote / isResolved / isOwner / canManage / canPublish', async () => {
    const c = build({ topic: { type: 'question', acceptedAnswerId: 9, author: { slug: 'viewer' } as any, status: 'draft' } });
    await c.ngOnInit();
    expect(m(c).showVote()).toBeTrue();
    expect(m(c).isResolved()).toBeTrue();
    expect(m(c).isOwner()).toBeTrue();
    expect(m(c).canManage()).toBeTrue();
    expect(m(c).canPublish()).toBeTrue();
  });

  it('canManage via admin même sans ownership', async () => {
    const c = build({ topic: { author: { slug: 'someone' } as any } });
    await c.ngOnInit();
    expect(m(c).isOwner()).toBeFalse();
    expect(m(c).canManage()).toBeFalse();
    auth.admin.set(true);
    expect(m(c).canManage()).toBeTrue();
  });

  it('showMemberActions caché pour le staff', async () => {
    const c = build();
    await c.ngOnInit();
    expect(m(c).showMemberActions()).toBeTrue();
    auth.moderator.set(true);
    expect(m(c).showMemberActions()).toBeFalse();
  });

  // ===== displayName =====

  it('displayName', () => {
    const c = build();
    expect(m(c).displayName(null)).toBe('forum.topicDetail.unknownUser');
    expect(m(c).displayName({ username: ' ', slug: 's' })).toBe('s');
  });

  // ===== vote optimiste =====

  it('vote applique l état optimiste puis confirme par le back', async () => {
    const c = build();
    await c.ngOnInit(); // score 3, myVote null
    await m(c).vote(1);
    expect(topicService.vote).toHaveBeenCalledWith(5, 1);
    expect(m(c).score()).toBe(4);
    expect(m(c).myVote()).toBe(1);
  });

  it('vote rollback en cas d erreur', async () => {
    const c = build();
    await c.ngOnInit();
    topicService.vote.and.returnValue(throwError(() => ({ error: { message: 'v-fail' } })));
    await m(c).vote(1);
    expect(m(c).score()).toBe(3);
    expect(m(c).myVote()).toBeNull();
    expect(toaster.error).toHaveBeenCalledWith('v-fail');
  });

  it('vote redirige l anonyme vers login', async () => {
    const c = build();
    await c.ngOnInit();
    auth.logged.set(false);
    await m(c).vote(1);
    expect(topicService.vote).not.toHaveBeenCalled();
    expect(router.navigate).toHaveBeenCalledWith(['/', 'en', 'login'], { queryParams: { redirect: '/en/forum/my-topic' } });
  });

  // ===== bookmark =====

  it('toggleSave no-op si endpoint indisponible', async () => {
    const c = build();
    await c.ngOnInit(); // saved null
    await m(c).toggleSave();
    expect(topicService.toggleSave).not.toHaveBeenCalled();
  });

  it('toggleSave bascule et confirme', async () => {
    const c = build({ topic: { isSaved: false } });
    await c.ngOnInit();
    await m(c).toggleSave();
    expect(topicService.toggleSave).toHaveBeenCalledWith(5, true);
    expect(m(c).saved()).toBeTrue();
    expect(toaster.success).toHaveBeenCalled();
  });

  it('toggleSave rollback en erreur', async () => {
    const c = build({ topic: { isSaved: false } });
    await c.ngOnInit();
    topicService.toggleSave.and.returnValue(throwError(() => ({ error: { message: 's-fail' } })));
    await m(c).toggleSave();
    expect(m(c).saved()).toBeFalse();
    expect(toaster.error).toHaveBeenCalledWith('s-fail');
  });

  // ===== signalement =====

  it('openReport ouvre la modale (connecté) sinon redirige', async () => {
    const c = build();
    await c.ngOnInit();
    m(c).openReport();
    expect(m(c).reportModalOpen()).toBeTrue();
    m(c).cancelReport();
    expect(m(c).reportModalOpen()).toBeFalse();
    auth.logged.set(false);
    m(c).openReport();
    expect(router.navigate).toHaveBeenCalled();
  });

  it('confirmReport signale puis ferme la modale', async () => {
    const c = build();
    await c.ngOnInit();
    await m(c).confirmReport('abuse');
    expect(topicService.report).toHaveBeenCalledWith(5, 'abuse');
    expect(m(c).reportModalOpen()).toBeFalse();
    expect(toaster.success).toHaveBeenCalled();
  });

  // ===== actions admin/modération =====

  it('publish publie et recharge', async () => {
    const c = build({ topic: { status: 'draft', author: { slug: 'viewer' } as any } });
    await c.ngOnInit();
    topicService.getBySlug.calls.reset();
    await m(c).publish();
    expect(topicService.publish).toHaveBeenCalledWith(5);
    expect(topicService.getBySlug).toHaveBeenCalled();
  });

  it('remove supprime puis navigue vers le forum', async () => {
    const c = build();
    await c.ngOnInit();
    await m(c).remove();
    expect(topicService.delete).toHaveBeenCalledWith(5);
    expect(router.navigate).toHaveBeenCalledWith(['/', 'en', 'forum']);
  });

  it('togglePin / toggleLock inversent l état', async () => {
    const c = build({ topic: { isPinned: false, isLocked: true } });
    await c.ngOnInit();
    await m(c).togglePin();
    expect(topicService.pin).toHaveBeenCalledWith(5, true);
    await m(c).toggleLock();
    expect(topicService.lock).toHaveBeenCalledWith(5, false);
  });

  it('run remonte l erreur via le toaster', async () => {
    const c = build();
    await c.ngOnInit();
    topicService.publish.and.returnValue(throwError(() => ({ error: { message: 'pub-fail' } })));
    await m(c).publish();
    expect(toaster.error).toHaveBeenCalledWith('pub-fail');
    expect(m(c).mutating()).toBeFalse();
  });

  // ===== masquage =====

  it('toggleHide ouvre la modale quand non masqué', async () => {
    const c = build();
    await c.ngOnInit();
    m(c).toggleHide();
    expect(m(c).hideModalOpen()).toBeTrue();
    m(c).cancelHide();
    expect(m(c).hideModalOpen()).toBeFalse();
  });

  it('toggleHide réaffiche immédiatement quand masqué', async () => {
    const c = build({ topic: { isHidden: true } });
    await c.ngOnInit();
    m(c).toggleHide();
    await Promise.resolve();
    expect(moderation.unhideTopic).toHaveBeenCalledWith(5);
  });

  it('confirmHide masque puis ferme la modale', async () => {
    const c = build();
    await c.ngOnInit();
    m(c).hideModalOpen.set(true);
    await m(c).confirmHide('spam');
    expect(moderation.hideTopic).toHaveBeenCalledWith(5, 'spam');
    expect(m(c).hideModalOpen()).toBeFalse();
  });

  // ===== copie snippet =====

  it('copySnippet écrit dans le presse-papiers et fixe le feedback', async () => {
    const c = build();
    await c.ngOnInit();
    const writeText = jasmine.createSpy('writeText').and.resolveTo(undefined);
    const original = (navigator as any).clipboard;
    Object.defineProperty(navigator, 'clipboard', { value: { writeText }, configurable: true });
    await m(c).copySnippet('code', 9, 'f.cs');
    expect(writeText).toHaveBeenCalledWith('code');
    expect(m(c).copiedId()).toBe(9);
    Object.defineProperty(navigator, 'clipboard', { value: original, configurable: true });
  });

  it('copySnippet sans clipboard toaste une erreur', async () => {
    const c = build();
    await c.ngOnInit();
    const original = (navigator as any).clipboard;
    Object.defineProperty(navigator, 'clipboard', { value: undefined, configurable: true });
    await m(c).copySnippet('code', 9);
    expect(toaster.error).toHaveBeenCalled();
    Object.defineProperty(navigator, 'clipboard', { value: original, configurable: true });
  });
});
