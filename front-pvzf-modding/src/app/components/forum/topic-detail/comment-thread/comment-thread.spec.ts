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
import { CommentDto, TopicDetail } from '../../../../models/forum/forum.model';

function makeComment(over: Partial<CommentDto> = {}): CommentDto {
  return {
    id: 1,
    parentCommentId: null,
    author: { id: 2, username: 'Bob', slug: 'bob', role: 'USER' } as any,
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
    author: { id: 9, username: 'TopicAuthor', slug: 'author', role: 'USER' } as any,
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
    commentService.listForTopic.and.returnValue(of({ items: [makeComment()], total: 1 } as any));
    commentService.create.and.returnValue(of({} as any));
    commentService.update.and.returnValue(of({} as any));
    commentService.delete.and.returnValue(of({} as any));

    topicService = jasmine.createSpyObj<TopicService>('TopicService', ['acceptAnswer']);
    topicService.acceptAnswer.and.returnValue(of({} as any));

    moderation = jasmine.createSpyObj<ModerationService>('ModerationService', [
      'hideComment', 'unhideComment', 'reportComment',
    ]);
    moderation.hideComment.and.returnValue(of({} as any));
    moderation.unhideComment.and.returnValue(of({} as any));
    moderation.reportComment.and.returnValue(of({} as any));

    userRequest = jasmine.createSpyObj<UserRequestService>('UserRequestService', ['getUser']);
    userRequest.getUser.and.returnValue(of({ slug: 'bob' } as any));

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
        { provide: MarkdownService, useValue: { render: (s: string) => `<p>${s ?? ''}</p>` } },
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

  // accès aux membres protected
  const m = (c: CommentThreadComponent) => c as any;

  afterEach(() => TestBed.resetTestingModule());

  // ===== init / reload =====

  it('ngOnInit résout le slug courant et charge la première page', async () => {
    const c = build();
    await c.ngOnInit();
    expect(userRequest.getUser).toHaveBeenCalled();
    expect(m(c).comments().length).toBe(1);
    expect(m(c).total()).toBe(1);
    expect(m(c).currentUserSlug()).toBe('bob');
    expect(commentService.listForTopic).toHaveBeenCalledWith(7, 20, 0, 'Top');
  });

  it('ngOnInit ne charge pas l utilisateur si anonyme', async () => {
    const c = build();
    authState.logged.set(false);
    await c.ngOnInit();
    expect(userRequest.getUser).not.toHaveBeenCalled();
    expect(m(c).currentUserSlug()).toBeNull();
  });

  it('reload remonte une erreur de chargement', async () => {
    const c = build();
    commentService.listForTopic.and.returnValue(throwError(() => ({ error: { message: 'load-fail' } })));
    await c.reload();
    expect(toaster.error).toHaveBeenCalledWith('load-fail');
    expect(m(c).loading()).toBeFalse();
  });

  // ===== pagination =====

  it('hasMore et loadMore ajoutent la page suivante', async () => {
    const c = build();
    commentService.listForTopic.and.returnValue(of({ items: [makeComment({ id: 1 })], total: 3 } as any));
    await c.reload();
    expect(m(c).hasMore()).toBeTrue();

    commentService.listForTopic.and.returnValue(of({ items: [makeComment({ id: 2 }), makeComment({ id: 3 })], total: 3 } as any));
    await m(c).loadMore();
    expect(m(c).comments().length).toBe(3);
    expect(m(c).hasMore()).toBeFalse();
  });

  it('loadMore est no-op sans page restante', async () => {
    const c = build();
    await c.reload(); // 1/1
    commentService.listForTopic.calls.reset();
    await m(c).loadMore();
    expect(commentService.listForTopic).not.toHaveBeenCalled();
  });

  it('setSort change le tri et recharge (no-op si inchangé)', async () => {
    const c = build();
    await c.reload();
    commentService.listForTopic.calls.reset();
    m(c).setSort('Top'); // inchangé
    expect(commentService.listForTopic).not.toHaveBeenCalled();
    m(c).setSort('Newest');
    expect(m(c).sort()).toBe('Newest');
    expect(commentService.listForTopic).toHaveBeenCalledWith(7, 20, 0, 'Newest');
  });

  // ===== helpers affichage =====

  it('displayName retombe sur slug puis sur libellé inconnu', () => {
    const c = build();
    expect(m(c).displayName({ username: '  ', slug: 'bob' })).toBe('bob');
    expect(m(c).displayName({ username: 'Bob', slug: 'bob' })).toBe('Bob');
    expect(m(c).displayName(null)).toBe('forum.topicDetail.unknownUser');
  });

  it('isHidden / canShowBody gèrent suppression et masquage modération', () => {
    const c = build();
    expect(m(c).isHidden(makeComment({ isDeleted: true }))).toBeTrue();
    expect(m(c).isHidden(makeComment({ bodyMarkdown: '' }))).toBeTrue();
    expect(m(c).canShowBody(makeComment({ isDeleted: true }))).toBeFalse();

    const hidden = makeComment({ isHidden: true, bodyMarkdown: 'secret' });
    expect(m(c).canShowBody(hidden)).toBeFalse(); // non staff
    authState.moderator.set(true);
    expect(m(c).canShowBody(hidden)).toBeTrue(); // staff voit le corps
    expect(m(c).isModHidden(hidden)).toBeTrue();
  });

  // ===== gating =====

  it('isOwner / canEdit / canDelete suivent l ownership et le rôle', async () => {
    const c = build();
    await c.ngOnInit(); // slug = bob
    const own = makeComment({ author: { slug: 'bob' } as any });
    const other = makeComment({ author: { slug: 'alice' } as any });
    expect(m(c).isOwner(own)).toBeTrue();
    expect(m(c).canEdit(own)).toBeTrue();
    expect(m(c).canEdit(other)).toBeFalse();
    expect(m(c).canDelete(other)).toBeFalse();
    authState.moderator.set(true);
    expect(m(c).canDelete(other)).toBeTrue();
  });

  it('canAcceptAnswer : question + auteur du topic, racine seulement', async () => {
    const c = build();
    await c.ngOnInit();
    m(c).currentUserSlug.set('author'); // = topic.author.slug
    expect(m(c).canAcceptAnswer(makeComment())).toBeTrue();
    expect(m(c).canAcceptAnswer(makeComment({ parentCommentId: 5 }))).toBeFalse();
    m(c).currentUserSlug.set('bob');
    expect(m(c).canAcceptAnswer(makeComment())).toBeFalse();
  });

  it('canAcceptAnswer false hors question', async () => {
    const c = build({ topic: { type: 'tutorial' } });
    await c.ngOnInit();
    expect(m(c).canAcceptAnswer(makeComment())).toBeFalse();
  });

  it('canReport : connecté, non gelé, pas le sien, pas staff', async () => {
    const c = build();
    await c.ngOnInit();
    const other = makeComment({ author: { slug: 'alice' } as any });
    expect(m(c).canReport(other)).toBeTrue();
    expect(m(c).canReport(makeComment({ author: { slug: 'bob' } as any }))).toBeFalse(); // le sien
    authState.frozen.set(true);
    expect(m(c).canReport(other)).toBeFalse();
    authState.frozen.set(false);
    authState.moderator.set(true);
    expect(m(c).canReport(other)).toBeFalse(); // staff
  });

  it('canModerateComment exige staff et non supprimé', () => {
    const c = build();
    expect(m(c).canModerateComment(makeComment())).toBeFalse();
    authState.moderator.set(true);
    expect(m(c).canModerateComment(makeComment())).toBeTrue();
    expect(m(c).canModerateComment(makeComment({ isDeleted: true }))).toBeFalse();
  });

  // ===== masquage =====

  it('toggleHide ouvre la modale motif quand non masqué', () => {
    const c = build();
    m(c).toggleHide(makeComment({ id: 5, isHidden: false }));
    expect(m(c).hideTargetId()).toBe(5);
    m(c).cancelHide();
    expect(m(c).hideTargetId()).toBeNull();
  });

  it('toggleHide réaffiche immédiatement quand masqué', async () => {
    const c = build();
    await m(c).toggleHide(makeComment({ id: 5, isHidden: true }));
    expect(moderation.unhideComment).toHaveBeenCalledWith(5);
    expect(toaster.success).toHaveBeenCalled();
  });

  it('confirmHide masque puis recharge et émet changed', async () => {
    const c = build();
    const changed = jasmine.createSpy('changed');
    c.changed.subscribe(changed);
    m(c).hideTargetId.set(8);
    await m(c).confirmHide('spam');
    expect(moderation.hideComment).toHaveBeenCalledWith(8, 'spam');
    expect(changed).toHaveBeenCalled();
    expect(m(c).hideTargetId()).toBeNull();
  });

  it('confirmHide no-op sans cible', async () => {
    const c = build();
    await m(c).confirmHide('x');
    expect(moderation.hideComment).not.toHaveBeenCalled();
  });

  // ===== signalement =====

  it('openReport / confirmReport / cancelReport', async () => {
    const c = build();
    m(c).openReport(makeComment({ id: 3 }));
    expect(m(c).reportTargetId()).toBe(3);
    await m(c).confirmReport('abuse');
    expect(moderation.reportComment).toHaveBeenCalledWith(3, 'abuse');
    expect(toaster.success).toHaveBeenCalled();
    expect(m(c).reportTargetId()).toBeNull();
  });

  it('confirmReport remonte l erreur', async () => {
    const c = build();
    m(c).reportTargetId.set(3);
    moderation.reportComment.and.returnValue(throwError(() => ({ error: { message: 'rep-fail' } })));
    await m(c).confirmReport('x');
    expect(toaster.error).toHaveBeenCalledWith('rep-fail');
  });

  // ===== brouillons / inputs =====

  it('toggleReply bascule l ouverture par commentaire', () => {
    const c = build();
    m(c).toggleReply(4);
    expect(m(c).openReplyFor()).toBe(4);
    m(c).toggleReply(4);
    expect(m(c).openReplyFor()).toBeNull();
  });

  it('onReplyInput / replyValue et onRootInput pilotent les brouillons', () => {
    const c = build();
    m(c).onReplyInput(4, { target: { value: 'reply text' } });
    expect(m(c).replyValue(4)).toBe('reply text');
    expect(m(c).replyValue(99)).toBe('');
    m(c).onRootInput({ target: { value: 'root text' } });
    expect(m(c).rootDraft()).toBe('root text');
  });

  // ===== image markdown =====

  it('onImageUploaded insère l image dans le brouillon racine et réponse', () => {
    const c = build();
    m(c).onImageUploaded('root', { url: 'u', alt: '[x]' });
    expect(m(c).rootDraft()).toBe('![x](u)');
    m(c).replyDrafts.set({ 4: 'hi' });
    m(c).onImageUploaded(4, { url: 'u2', alt: 'y' });
    expect(m(c).replyValue(4)).toContain('hi\n\n![y](u2)');
    expect(m(c).imagePanelFor()).toBeNull();
  });

  it('toggleImagePanel bascule la cible', () => {
    const c = build();
    m(c).toggleImagePanel('root');
    expect(m(c).imagePanelFor()).toBe('root');
    m(c).toggleImagePanel('root');
    expect(m(c).imagePanelFor()).toBeNull();
  });

  // ===== création =====

  it('submitRoot refuse un corps vide', async () => {
    const c = build();
    m(c).rootDraft.set('   ');
    await m(c).submitRoot();
    expect(toaster.error).toHaveBeenCalled();
    expect(commentService.create).not.toHaveBeenCalled();
  });

  it('submitRoot bloqué si topic verrouillé', async () => {
    const c = build({ topic: { isLocked: true } });
    m(c).rootDraft.set('text');
    await m(c).submitRoot();
    expect(commentService.create).not.toHaveBeenCalled();
  });

  it('submitRoot crée, vide le brouillon et recharge', async () => {
    const c = build();
    m(c).rootDraft.set('a comment');
    await m(c).submitRoot();
    expect(commentService.create).toHaveBeenCalledWith(7, { bodyMarkdown: 'a comment' });
    expect(m(c).rootDraft()).toBe('');
  });

  it('create avertit l utilisateur anonyme', async () => {
    const c = build();
    authState.logged.set(false);
    m(c).rootDraft.set('a comment');
    await m(c).submitRoot();
    expect(toaster.warning).toHaveBeenCalled();
    expect(commentService.create).not.toHaveBeenCalled();
  });

  it('submitReply crée avec parentCommentId et ferme le formulaire', async () => {
    const c = build();
    m(c).replyDrafts.set({ 4: 'a reply' });
    m(c).openReplyFor.set(4);
    await m(c).submitReply(4);
    expect(commentService.create).toHaveBeenCalledWith(7, { bodyMarkdown: 'a reply', parentCommentId: 4 });
    expect(m(c).openReplyFor()).toBeNull();
  });

  it('create remonte l erreur de soumission', async () => {
    const c = build();
    commentService.create.and.returnValue(throwError(() => ({ error: { message: 'sub-fail' } })));
    m(c).rootDraft.set('a comment');
    await m(c).submitRoot();
    expect(toaster.error).toHaveBeenCalledWith('sub-fail');
  });

  // ===== édition =====

  it('startEdit / cancelEdit pilotent le buffer', () => {
    const c = build();
    m(c).startEdit(makeComment({ id: 9, bodyMarkdown: 'orig' }));
    expect(m(c).editingId()).toBe(9);
    expect(m(c).editDraft()).toBe('orig');
    m(c).cancelEdit();
    expect(m(c).editingId()).toBeNull();
    expect(m(c).editDraft()).toBe('');
  });

  it('submitEdit met à jour puis recharge', async () => {
    const c = build();
    m(c).startEdit(makeComment({ id: 9 }));
    m(c).editDraft.set('edited');
    await m(c).submitEdit(makeComment({ id: 9 }));
    expect(commentService.update).toHaveBeenCalledWith(9, { bodyMarkdown: 'edited' });
    expect(m(c).editingId()).toBeNull();
  });

  it('submitEdit refuse un corps vide', async () => {
    const c = build();
    m(c).editDraft.set('  ');
    await m(c).submitEdit(makeComment());
    expect(commentService.update).not.toHaveBeenCalled();
  });

  // ===== delete / accept =====

  it('deleteComment supprime et recharge', async () => {
    const c = build();
    await m(c).deleteComment(makeComment({ id: 9 }));
    expect(commentService.delete).toHaveBeenCalledWith(9);
    expect(toaster.success).toHaveBeenCalled();
  });

  it('deleteComment remonte l erreur', async () => {
    const c = build();
    commentService.delete.and.returnValue(throwError(() => ({ error: { message: 'del-fail' } })));
    await m(c).deleteComment(makeComment({ id: 9 }));
    expect(toaster.error).toHaveBeenCalledWith('del-fail');
  });

  it('acceptAnswer accepte la réponse et recharge', async () => {
    const c = build();
    await m(c).acceptAnswer(makeComment({ id: 9 }));
    expect(topicService.acceptAnswer).toHaveBeenCalledWith(7, 9);
    expect(toaster.success).toHaveBeenCalled();
  });

  it('renderBody passe par le service markdown', () => {
    const c = build();
    expect(m(c).renderBody(makeComment({ bodyMarkdown: 'x' }))).toBe('<p>x</p>');
  });
});
