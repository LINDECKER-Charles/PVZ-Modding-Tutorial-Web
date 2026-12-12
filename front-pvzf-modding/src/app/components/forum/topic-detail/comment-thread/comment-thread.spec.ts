import { TestBed } from '@angular/core/testing';
import { signal } from '@angular/core';
import { of, throwError } from 'rxjs';

import { CommentThreadComponent } from './comment-thread';
import { CommentService } from '../../../../services/request/forum/comment.service';
import { UserRequestService } from '../../../../services/request/user/user-request.service';
import { AuthService } from '../../../../services/request/auth.service';
import { SsrTransferWindow } from '../../../../services/core/ssr-transfer-window';
import { ToastService } from '../../../../services/toaster/toast.service';
import { commonTestProviders } from '../../../../../testing/test-setup';
import { CommentDto, ServiceResult, TopicDetail } from '../../../../models/forum/forum.model';
import { PagedResult } from '../../../../models/interface/paged';
import { UserModel } from '../../../../models/user/user.model';

function makeComment(over: Partial<CommentDto> = {}): CommentDto {
  return {
    id: 1,
    parentCommentId: null,
    author: { id: 2, username: 'Bob', slug: 'bob', role: 'USER' } as unknown as CommentDto['author'],
    bodyMarkdown: 'hello',
    isDeleted: false,
    isAcceptedAnswer: false,
    reactions: [],
    score: 0,
    myVote: 'none',
    createdAt: '2026-01-01T00:00:00Z',
    replies: [],
    ...over,
  };
}

function makeTopic(over: Partial<TopicDetail> = {}): TopicDetail {
  return {
    id: 7,
    slug: 't',
    title: 'T',
    type: 'question',
    status: 'published',
    bodyMarkdown: '',
    author: { id: 9, username: 'TopicAuthor', slug: 'author', role: 'USER' } as unknown as TopicDetail['author'],
    tags: [],
    snippets: [],
    reactions: [],
    viewCount: 0,
    score: 0,
    myVote: null,
    isPinned: false,
    isLocked: false,
    createdAt: '2026-01-01T00:00:00Z',
    language: 'en',
    ...over,
  };
}

describe('CommentThreadComponent (logic)', () => {
  let commentService: jasmine.SpyObj<CommentService>;
  let userRequest: jasmine.SpyObj<UserRequestService>;
  let toaster: jasmine.SpyObj<ToastService>;
  let authState: {
    logged: ReturnType<typeof signal<boolean>>;
    moderator: ReturnType<typeof signal<boolean>>;
    frozen: ReturnType<typeof signal<boolean>>;
    ready: ReturnType<typeof signal<boolean>>;
  };
  let ssrWindowOpen = false;

  function build(over: { topic?: Partial<TopicDetail> } = {}): CommentThreadComponent {
    commentService = jasmine.createSpyObj<CommentService>('CommentService', ['listForTopic', 'create', 'update', 'delete']);
    commentService.listForTopic.and.returnValue(of({ items: [makeComment()], total: 1 } as unknown as PagedResult<CommentDto>));
    commentService.create.and.returnValue(of({} as ServiceResult));
    commentService.update.and.returnValue(of({} as ServiceResult));
    commentService.delete.and.returnValue(of({} as ServiceResult));

    userRequest = jasmine.createSpyObj<UserRequestService>('UserRequestService', ['getUser']);
    userRequest.getUser.and.returnValue(of({ slug: 'bob' } as unknown as UserModel));

    toaster = jasmine.createSpyObj<ToastService>('ToastService', ['success', 'error', 'warning']);

    authState = { logged: signal(true), moderator: signal(false), frozen: signal(false), ready: signal(true) };

    TestBed.configureTestingModule({
      imports: [CommentThreadComponent],
      providers: [
        ...commonTestProviders(),
        { provide: CommentService, useValue: commentService },
        { provide: UserRequestService, useValue: userRequest },
        { provide: ToastService, useValue: toaster },
        {
          provide: AuthService,
          useValue: {
            isLogged: () => authState.logged(),
            isModerator: () => authState.moderator(),
            isModeratorSignal: authState.moderator,
            isFrozenSignal: authState.frozen,
            isLoggedSignal: authState.logged,
            isModdeurSignal: signal(false),
            isReadySignal: authState.ready,
          },
        },
        { provide: SsrTransferWindow, useValue: { isOpen: () => ssrWindowOpen } },
      ],
    });

    const c = TestBed.createComponent(CommentThreadComponent).componentInstance;
    c.topic = makeTopic(over.topic);
    return c;
  }

  afterEach(() => {
    ssrWindowOpen = false;
    TestBed.resetTestingModule();
  });

  // ===== init / reload =====

  it('ngOnInit résout le slug courant et charge la première page', async () => {
    const c = build();
    await c.ngOnInit();
    expect(userRequest.getUser).toHaveBeenCalled();
    expect(c['comments']().length).toBe(1);
    expect(c['total']()).toBe(1);
    expect(c['currentUserSlug']()).toBe('bob');
    expect(commentService.listForTopic).toHaveBeenCalledWith(7, 20, 0, 'Top', false);
  });

  /** Rendu + effets (Angular appelle ngOnInit au premier passage), puis promesses en attente. */
  async function settle(): Promise<void> {
    TestBed.tick();
    await new Promise((resolve) => setTimeout(resolve));
    TestBed.tick();
    await new Promise((resolve) => setTimeout(resolve));
  }

  it('première page servie par le rendu SSR anonyme : revalidée en frais, sans état de chargement', async () => {
    ssrWindowOpen = true;
    const c = build();
    const loadingStates: boolean[] = [];
    await settle();
    loadingStates.push(c['loading']());

    expect(commentService.listForTopic.calls.allArgs()).toEqual([[7, 20, 0, 'Top', false], [7, 20, 0, 'Top', true]]);
    expect(userRequest.getUser).toHaveBeenCalledTimes(1);
    expect(loadingStates).toEqual([false]);
  });

  it('session restaurée après le chargement : slug courant résolu et fil revalidé', async () => {
    const c = build();
    authState.logged.set(false);
    authState.ready.set(false);
    await settle();
    expect(c['currentUserSlug']()).toBeNull();

    authState.logged.set(true);
    authState.ready.set(true);
    await settle();

    expect(c['currentUserSlug']()).toBe('bob');
    expect(commentService.listForTopic.calls.allArgs()).toEqual([[7, 20, 0, 'Top', false], [7, 20, 0, 'Top', true]]);
  });

  it('ngOnInit ne charge pas l utilisateur si anonyme', async () => {
    const c = build();
    authState.logged.set(false);
    await c.ngOnInit();
    expect(userRequest.getUser).not.toHaveBeenCalled();
    expect(c['currentUserSlug']()).toBeNull();
  });

  it('reload remonte une erreur de chargement', async () => {
    const c = build();
    commentService.listForTopic.and.returnValue(throwError(() => ({ error: { message: 'load-fail' } })));
    await c.reload();
    expect(toaster.error).toHaveBeenCalledWith('load-fail');
    expect(c['loading']()).toBeFalse();
  });

  // ===== pagination =====

  it('hasMore et loadMore ajoutent la page suivante', async () => {
    const c = build();
    commentService.listForTopic.and.returnValue(of({ items: [makeComment({ id: 1 })], total: 3 } as unknown as PagedResult<CommentDto>));
    await c.reload();
    expect(c['hasMore']()).toBeTrue();

    commentService.listForTopic.and.returnValue(of({ items: [makeComment({ id: 2 }), makeComment({ id: 3 })], total: 3 } as unknown as PagedResult<CommentDto>));
    await c['loadMore']();
    expect(c['comments']().length).toBe(3);
    expect(c['hasMore']()).toBeFalse();
  });

  it('loadMore est no-op sans page restante', async () => {
    const c = build();
    await c.reload(); // 1/1
    commentService.listForTopic.calls.reset();
    await c['loadMore']();
    expect(commentService.listForTopic).not.toHaveBeenCalled();
  });

  it('setSort change le tri et recharge (no-op si inchangé)', async () => {
    const c = build();
    await c.reload();
    commentService.listForTopic.calls.reset();
    c['setSort']('Top'); // inchangé
    expect(commentService.listForTopic).not.toHaveBeenCalled();
    c['setSort']('Newest');
    expect(c['sort']()).toBe('Newest');
    expect(commentService.listForTopic).toHaveBeenCalledWith(7, 20, 0, 'Newest', true);
  });

  // ===== orchestration des comment-item =====

  it('onItemChanged recharge le fil et propage changed', async () => {
    const c = build();
    const changed = jasmine.createSpy('changed');
    c.changed.subscribe(changed);
    await c['onItemChanged']();
    expect(commentService.listForTopic).toHaveBeenCalledWith(7, 20, 0, 'Top', true);
    expect(changed).toHaveBeenCalled();
  });

  // ===== brouillons / inputs =====

  it('toggleReply bascule l ouverture par commentaire', () => {
    const c = build();
    c['toggleReply'](4);
    expect(c['openReplyFor']()).toBe(4);
    c['toggleReply'](4);
    expect(c['openReplyFor']()).toBeNull();
  });

  it('onReplyInput / replyValue et onRootInput pilotent les brouillons', () => {
    const c = build();
    c['onReplyInput'](4, { target: { value: 'reply text' } } as unknown as Event);
    expect(c['replyValue'](4)).toBe('reply text');
    expect(c['replyValue'](99)).toBe('');
    c['onRootInput']({ target: { value: 'root text' } } as unknown as Event);
    expect(c['rootDraft']()).toBe('root text');
  });

  // ===== image markdown =====

  it('onImageUploaded insère l image dans le brouillon racine et réponse', () => {
    const c = build();
    c['onImageUploaded']('root', { url: 'u', alt: '[x]' });
    expect(c['rootDraft']()).toBe('![x](u)');
    c['replyDrafts'].set({ 4: 'hi' });
    c['onImageUploaded'](4, { url: 'u2', alt: 'y' });
    expect(c['replyValue'](4)).toContain('hi\n\n![y](u2)');
    expect(c['imagePanelFor']()).toBeNull();
  });

  it('toggleImagePanel bascule la cible', () => {
    const c = build();
    c['toggleImagePanel']('root');
    expect(c['imagePanelFor']()).toBe('root');
    c['toggleImagePanel']('root');
    expect(c['imagePanelFor']()).toBeNull();
  });

  // ===== création =====

  it('submitRoot refuse un corps vide', async () => {
    const c = build();
    c['rootDraft'].set('   ');
    await c['submitRoot']();
    expect(toaster.error).toHaveBeenCalled();
    expect(commentService.create).not.toHaveBeenCalled();
  });

  it('submitRoot bloqué si topic verrouillé', async () => {
    const c = build({ topic: { isLocked: true } });
    c['rootDraft'].set('text');
    await c['submitRoot']();
    expect(commentService.create).not.toHaveBeenCalled();
  });

  it('submitRoot crée, vide le brouillon et recharge', async () => {
    const c = build();
    c['rootDraft'].set('a comment');
    await c['submitRoot']();
    expect(commentService.create).toHaveBeenCalledWith(7, { bodyMarkdown: 'a comment' });
    expect(c['rootDraft']()).toBe('');
  });

  it('create avertit l utilisateur anonyme', async () => {
    const c = build();
    authState.logged.set(false);
    c['rootDraft'].set('a comment');
    await c['submitRoot']();
    expect(toaster.warning).toHaveBeenCalled();
    expect(commentService.create).not.toHaveBeenCalled();
  });

  it('submitReply crée avec parentCommentId et ferme le formulaire', async () => {
    const c = build();
    c['replyDrafts'].set({ 4: 'a reply' });
    c['openReplyFor'].set(4);
    await c['submitReply'](4);
    expect(commentService.create).toHaveBeenCalledWith(7, { bodyMarkdown: 'a reply', parentCommentId: 4 });
    expect(c['openReplyFor']()).toBeNull();
  });

  it('create remonte l erreur de soumission', async () => {
    const c = build();
    commentService.create.and.returnValue(throwError(() => ({ error: { message: 'sub-fail' } })));
    c['rootDraft'].set('a comment');
    await c['submitRoot']();
    expect(toaster.error).toHaveBeenCalledWith('sub-fail');
  });
});
