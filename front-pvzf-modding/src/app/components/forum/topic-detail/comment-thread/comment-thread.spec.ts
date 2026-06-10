import { TestBed } from '@angular/core/testing';
import { signal } from '@angular/core';
import { of, throwError } from 'rxjs';

import { CommentThreadComponent } from './comment-thread';
import { CommentService } from '../../../../services/request/forum/comment.service';
import { TopicService } from '../../../../services/request/forum/topic.service';
import { ModerationService } from '../../../../services/request/moderation/moderation.service';
import { UserRequestService } from '../../../../services/request/user/user-request.service';
import { AuthService } from '../../../../services/request/auth.service';
import { ToastService } from '../../../../services/toaster/toast.service';
import { MarkdownService } from '../../../../services/forum/markdown.service';
import { commonTestProviders } from '../../../../../testing/test-setup';
import { CommentDto, ServiceResult, TopicDetail, UserPreview } from '../../../../models/forum/forum.model';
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
  let topicService: jasmine.SpyObj<TopicService>;
  let moderation: jasmine.SpyObj<ModerationService>;
  let userRequest: jasmine.SpyObj<UserRequestService>;
  let toaster: jasmine.SpyObj<ToastService>;
  let authState: {
    logged: ReturnType<typeof signal<boolean>>;
    moderator: ReturnType<typeof signal<boolean>>;
    frozen: ReturnType<typeof signal<boolean>>;
  };

  function build(over: { topic?: Partial<TopicDetail> } = {}): CommentThreadComponent {
    commentService = jasmine.createSpyObj<CommentService>('CommentService', ['listForTopic', 'create', 'update', 'delete']);
    commentService.listForTopic.and.returnValue(of({ items: [makeComment()], total: 1 } as unknown as PagedResult<CommentDto>));
    commentService.create.and.returnValue(of({} as ServiceResult));
    commentService.update.and.returnValue(of({} as ServiceResult));
    commentService.delete.and.returnValue(of({} as ServiceResult));

    topicService = jasmine.createSpyObj<TopicService>('TopicService', ['acceptAnswer']);
    topicService.acceptAnswer.and.returnValue(of({} as ServiceResult));

    moderation = jasmine.createSpyObj<ModerationService>('ModerationService', [
      'hideComment', 'unhideComment', 'reportComment',
    ]);
    moderation.hideComment.and.returnValue(of({} as ServiceResult));
    moderation.unhideComment.and.returnValue(of({} as ServiceResult));
    moderation.reportComment.and.returnValue(of({} as ServiceResult));

    userRequest = jasmine.createSpyObj<UserRequestService>('UserRequestService', ['getUser']);
    userRequest.getUser.and.returnValue(of({ slug: 'bob' } as unknown as UserModel));

    toaster = jasmine.createSpyObj<ToastService>('ToastService', ['success', 'error', 'warning']);

    authState = { logged: signal(true), moderator: signal(false), frozen: signal(false) };

    TestBed.configureTestingModule({
      imports: [CommentThreadComponent],
      providers: [
        ...commonTestProviders(),
        { provide: CommentService, useValue: commentService },
        { provide: TopicService, useValue: topicService },
        { provide: ModerationService, useValue: moderation },
        { provide: UserRequestService, useValue: userRequest },
        { provide: ToastService, useValue: toaster },
        { provide: MarkdownService, useValue: { renderTrusted: (s: string) => `<p>${s ?? ''}</p>` } },
        {
          provide: AuthService,
          useValue: {
            isLogged: () => authState.logged(),
            isModerator: () => authState.moderator(),
            isModeratorSignal: authState.moderator,
            isFrozenSignal: authState.frozen,
          },
        },
      ],
    });

    const c = TestBed.createComponent(CommentThreadComponent).componentInstance;
    c.topic = makeTopic(over.topic);
    return c;
  }

  afterEach(() => TestBed.resetTestingModule());

  // ===== init / reload =====

  it('ngOnInit résout le slug courant et charge la première page', async () => {
    const c = build();
    await c.ngOnInit();
    expect(userRequest.getUser).toHaveBeenCalled();
    expect(c['comments']().length).toBe(1);
    expect(c['total']()).toBe(1);
    expect(c['currentUserSlug']()).toBe('bob');
    expect(commentService.listForTopic).toHaveBeenCalledWith(7, 20, 0, 'Top');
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
    expect(commentService.listForTopic).toHaveBeenCalledWith(7, 20, 0, 'Newest');
  });

  // ===== helpers affichage =====

  it('displayName retombe sur slug puis sur libellé inconnu', () => {
    const c = build();
    expect(c['displayName']({ username: '  ', slug: 'bob' } as unknown as UserPreview)).toBe('bob');
    expect(c['displayName']({ username: 'Bob', slug: 'bob' } as unknown as UserPreview)).toBe('Bob');
    expect(c['displayName'](null)).toBe('forum.topicDetail.unknownUser');
  });

  it('isHidden / canShowBody gèrent suppression et masquage modération', () => {
    const c = build();
    expect(c['isHidden'](makeComment({ isDeleted: true }))).toBeTrue();
    expect(c['isHidden'](makeComment({ bodyMarkdown: '' }))).toBeTrue();
    expect(c['canShowBody'](makeComment({ isDeleted: true }))).toBeFalse();

    const hidden = makeComment({ isHidden: true, bodyMarkdown: 'secret' });
    expect(c['canShowBody'](hidden)).toBeFalse(); // non staff
    authState.moderator.set(true);
    expect(c['canShowBody'](hidden)).toBeTrue(); // staff voit le corps
    expect(c['isModHidden'](hidden)).toBeTrue();
  });

  // ===== gating =====

  it('isOwner / canEdit / canDelete suivent l ownership et le rôle', async () => {
    const c = build();
    await c.ngOnInit(); // slug = bob
    const own = makeComment({ author: { slug: 'bob' } as unknown as CommentDto['author'] });
    const other = makeComment({ author: { slug: 'alice' } as unknown as CommentDto['author'] });
    expect(c['isOwner'](own)).toBeTrue();
    expect(c['canEdit'](own)).toBeTrue();
    expect(c['canEdit'](other)).toBeFalse();
    expect(c['canDelete'](other)).toBeFalse();
    authState.moderator.set(true);
    expect(c['canDelete'](other)).toBeTrue();
  });

  it('canAcceptAnswer : question + auteur du topic, racine seulement', async () => {
    const c = build();
    await c.ngOnInit();
    c['currentUserSlug'].set('author'); // = topic.author.slug
    expect(c['canAcceptAnswer'](makeComment())).toBeTrue();
    expect(c['canAcceptAnswer'](makeComment({ parentCommentId: 5 }))).toBeFalse();
    c['currentUserSlug'].set('bob');
    expect(c['canAcceptAnswer'](makeComment())).toBeFalse();
  });

  it('canAcceptAnswer false hors question', async () => {
    const c = build({ topic: { type: 'tutorial' } });
    await c.ngOnInit();
    expect(c['canAcceptAnswer'](makeComment())).toBeFalse();
  });

  it('canReport : connecté, non gelé, pas le sien, pas staff', async () => {
    const c = build();
    await c.ngOnInit();
    const other = makeComment({ author: { slug: 'alice' } as unknown as CommentDto['author'] });
    expect(c['canReport'](other)).toBeTrue();
    expect(c['canReport'](makeComment({ author: { slug: 'bob' } as unknown as CommentDto['author'] }))).toBeFalse(); // le sien
    authState.frozen.set(true);
    expect(c['canReport'](other)).toBeFalse();
    authState.frozen.set(false);
    authState.moderator.set(true);
    expect(c['canReport'](other)).toBeFalse(); // staff
  });

  it('canModerateComment exige staff et non supprimé', () => {
    const c = build();
    expect(c['canModerateComment'](makeComment())).toBeFalse();
    authState.moderator.set(true);
    expect(c['canModerateComment'](makeComment())).toBeTrue();
    expect(c['canModerateComment'](makeComment({ isDeleted: true }))).toBeFalse();
  });

  // ===== masquage =====

  it('toggleHide ouvre la modale motif quand non masqué', () => {
    const c = build();
    c['toggleHide'](makeComment({ id: 5, isHidden: false }));
    expect(c['hideTargetId']()).toBe(5);
    c['cancelHide']();
    expect(c['hideTargetId']()).toBeNull();
  });

  it('toggleHide réaffiche immédiatement quand masqué', async () => {
    const c = build();
    await c['toggleHide'](makeComment({ id: 5, isHidden: true }));
    expect(moderation.unhideComment).toHaveBeenCalledWith(5);
    expect(toaster.success).toHaveBeenCalled();
  });

  it('confirmHide masque puis recharge et émet changed', async () => {
    const c = build();
    const changed = jasmine.createSpy('changed');
    c.changed.subscribe(changed);
    c['hideTargetId'].set(8);
    await c['confirmHide']('spam');
    expect(moderation.hideComment).toHaveBeenCalledWith(8, 'spam');
    expect(changed).toHaveBeenCalled();
    expect(c['hideTargetId']()).toBeNull();
  });

  it('confirmHide no-op sans cible', async () => {
    const c = build();
    await c['confirmHide']('x');
    expect(moderation.hideComment).not.toHaveBeenCalled();
  });

  // ===== signalement =====

  it('openReport / confirmReport / cancelReport', async () => {
    const c = build();
    c['openReport'](makeComment({ id: 3 }));
    expect(c['reportTargetId']()).toBe(3);
    await c['confirmReport']('abuse');
    expect(moderation.reportComment).toHaveBeenCalledWith(3, 'abuse');
    expect(toaster.success).toHaveBeenCalled();
    expect(c['reportTargetId']()).toBeNull();
  });

  it('confirmReport remonte l erreur', async () => {
    const c = build();
    c['reportTargetId'].set(3);
    moderation.reportComment.and.returnValue(throwError(() => ({ error: { message: 'rep-fail' } })));
    await c['confirmReport']('x');
    expect(toaster.error).toHaveBeenCalledWith('rep-fail');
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

  // ===== édition =====

  it('startEdit / cancelEdit pilotent le buffer', () => {
    const c = build();
    c['startEdit'](makeComment({ id: 9, bodyMarkdown: 'orig' }));
    expect(c['editingId']()).toBe(9);
    expect(c['editDraft']()).toBe('orig');
    c['cancelEdit']();
    expect(c['editingId']()).toBeNull();
    expect(c['editDraft']()).toBe('');
  });

  it('submitEdit met à jour puis recharge', async () => {
    const c = build();
    c['startEdit'](makeComment({ id: 9 }));
    c['editDraft'].set('edited');
    await c['submitEdit'](makeComment({ id: 9 }));
    expect(commentService.update).toHaveBeenCalledWith(9, { bodyMarkdown: 'edited' });
    expect(c['editingId']()).toBeNull();
  });

  it('submitEdit refuse un corps vide', async () => {
    const c = build();
    c['editDraft'].set('  ');
    await c['submitEdit'](makeComment());
    expect(commentService.update).not.toHaveBeenCalled();
  });

  // ===== delete / accept =====

  it('deleteComment supprime et recharge', async () => {
    const c = build();
    await c['deleteComment'](makeComment({ id: 9 }));
    expect(commentService.delete).toHaveBeenCalledWith(9);
    expect(toaster.success).toHaveBeenCalled();
  });

  it('deleteComment remonte l erreur', async () => {
    const c = build();
    commentService.delete.and.returnValue(throwError(() => ({ error: { message: 'del-fail' } })));
    await c['deleteComment'](makeComment({ id: 9 }));
    expect(toaster.error).toHaveBeenCalledWith('del-fail');
  });

  it('acceptAnswer accepte la réponse et recharge', async () => {
    const c = build();
    await c['acceptAnswer'](makeComment({ id: 9 }));
    expect(topicService.acceptAnswer).toHaveBeenCalledWith(7, 9);
    expect(toaster.success).toHaveBeenCalled();
  });

  it('renderBody passe par le service markdown', () => {
    const c = build();
    expect(c['renderBody'](makeComment({ bodyMarkdown: 'x' }))).toBe('<p>x</p>');
  });
});
