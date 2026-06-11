import { ComponentFixture, TestBed } from '@angular/core/testing';
import { signal } from '@angular/core';
import { of, throwError } from 'rxjs';

import { CommentItemComponent } from './comment-item';
import { CommentService } from '../../../../../services/request/forum/comment.service';
import { ReactionService } from '../../../../../services/request/forum/reaction.service';
import { TopicService } from '../../../../../services/request/forum/topic.service';
import { ModerationService } from '../../../../../services/request/moderation/moderation.service';
import { AuthService } from '../../../../../services/request/auth.service';
import { ToastService } from '../../../../../services/toaster/toast.service';
import { MarkdownService } from '../../../../../services/forum/markdown.service';
import { commonTestProviders } from '../../../../../../testing/test-setup';
import { CommentDto, ServiceResult, TopicDetail, UserPreview } from '../../../../../models/forum/forum.model';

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

describe('CommentItemComponent (logic)', () => {
  let commentService: jasmine.SpyObj<CommentService>;
  let reactionService: jasmine.SpyObj<ReactionService>;
  let topicService: jasmine.SpyObj<TopicService>;
  let moderation: jasmine.SpyObj<ModerationService>;
  let toaster: jasmine.SpyObj<ToastService>;
  let authState: {
    logged: ReturnType<typeof signal<boolean>>;
    moderator: ReturnType<typeof signal<boolean>>;
    frozen: ReturnType<typeof signal<boolean>>;
  };
  let fixture: ComponentFixture<CommentItemComponent>;

  function build(over: {
    comment?: Partial<CommentDto>;
    topic?: Partial<TopicDetail>;
    root?: boolean;
    slug?: string | null;
  } = {}): CommentItemComponent {
    commentService = jasmine.createSpyObj<CommentService>('CommentService', ['update', 'delete']);
    commentService.update.and.returnValue(of({} as ServiceResult));
    commentService.delete.and.returnValue(of({} as ServiceResult));

    reactionService = jasmine.createSpyObj<ReactionService>('ReactionService', ['toggle']);
    reactionService.toggle.and.returnValue(of({} as ServiceResult));

    topicService = jasmine.createSpyObj<TopicService>('TopicService', ['acceptAnswer']);
    topicService.acceptAnswer.and.returnValue(of({} as ServiceResult));

    moderation = jasmine.createSpyObj<ModerationService>('ModerationService', [
      'hideComment', 'unhideComment', 'reportComment',
    ]);
    moderation.hideComment.and.returnValue(of({} as ServiceResult));
    moderation.unhideComment.and.returnValue(of({} as ServiceResult));
    moderation.reportComment.and.returnValue(of({} as ServiceResult));

    toaster = jasmine.createSpyObj<ToastService>('ToastService', ['success', 'error', 'warning']);

    authState = { logged: signal(true), moderator: signal(false), frozen: signal(false) };

    TestBed.configureTestingModule({
      imports: [CommentItemComponent],
      providers: [
        ...commonTestProviders(),
        { provide: CommentService, useValue: commentService },
        { provide: ReactionService, useValue: reactionService },
        { provide: TopicService, useValue: topicService },
        { provide: ModerationService, useValue: moderation },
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

    fixture = TestBed.createComponent(CommentItemComponent);
    fixture.componentRef.setInput('comment', makeComment(over.comment));
    fixture.componentRef.setInput('topic', makeTopic(over.topic));
    fixture.componentRef.setInput('root', over.root ?? true);
    fixture.componentRef.setInput('currentUserSlug', over.slug !== undefined ? over.slug : 'bob');
    return fixture.componentInstance;
  }

  function setComment(over: Partial<CommentDto>): void {
    fixture.componentRef.setInput('comment', makeComment(over));
  }

  afterEach(() => TestBed.resetTestingModule());

  // ===== helpers affichage =====

  it('displayName retombe sur slug puis sur libellé inconnu', () => {
    const c = build();
    expect(c['displayName']({ username: '  ', slug: 'bob' } as unknown as UserPreview)).toBe('bob');
    expect(c['displayName']({ username: 'Bob', slug: 'bob' } as unknown as UserPreview)).toBe('Bob');
    expect(c['displayName'](null)).toBe('forum.topicDetail.unknownUser');
  });

  it('isHidden / canShowBody gèrent suppression et masquage modération', () => {
    const c = build();
    setComment({ isDeleted: true });
    expect(c['isHidden']()).toBeTrue();
    expect(c['canShowBody']()).toBeFalse();
    setComment({ bodyMarkdown: '' });
    expect(c['isHidden']()).toBeTrue();

    setComment({ isHidden: true, bodyMarkdown: 'secret' });
    expect(c['canShowBody']()).toBeFalse(); // non staff
    authState.moderator.set(true);
    expect(c['canShowBody']()).toBeTrue(); // staff voit le corps
    expect(c['isModHidden']()).toBeTrue();
  });

  it('renderedBody passe par le service markdown', () => {
    const c = build({ comment: { bodyMarkdown: 'x' } });
    expect(c['renderedBody']()).toBe('<p>x</p>');
  });

  // ===== gating =====

  it('isOwner / canEdit / canDelete suivent l ownership et le rôle', () => {
    const c = build(); // slug courant = bob
    setComment({ author: { slug: 'bob' } as unknown as CommentDto['author'] });
    expect(c['isOwner']()).toBeTrue();
    expect(c['canEdit']()).toBeTrue();
    setComment({ author: { slug: 'alice' } as unknown as CommentDto['author'] });
    expect(c['canEdit']()).toBeFalse();
    expect(c['canDelete']()).toBeFalse();
    authState.moderator.set(true);
    expect(c['canDelete']()).toBeTrue();
  });

  it('canAcceptAnswer : question + auteur du topic, racine seulement', () => {
    const c = build({ slug: 'author' }); // = topic.author.slug
    expect(c['canAcceptAnswer']()).toBeTrue();
    setComment({ parentCommentId: 5 });
    expect(c['canAcceptAnswer']()).toBeFalse();
    setComment({});
    fixture.componentRef.setInput('currentUserSlug', 'bob');
    expect(c['canAcceptAnswer']()).toBeFalse();
  });

  it('canAcceptAnswer false hors question', () => {
    const c = build({ topic: { type: 'tutorial' }, slug: 'author' });
    expect(c['canAcceptAnswer']()).toBeFalse();
  });

  it('canReport : connecté, non gelé, pas le sien, pas staff', () => {
    const c = build();
    setComment({ author: { slug: 'alice' } as unknown as CommentDto['author'] });
    expect(c['canReport']()).toBeTrue();
    setComment({ author: { slug: 'bob' } as unknown as CommentDto['author'] });
    expect(c['canReport']()).toBeFalse(); // le sien
    setComment({ author: { slug: 'alice' } as unknown as CommentDto['author'] });
    authState.frozen.set(true);
    expect(c['canReport']()).toBeFalse();
    authState.frozen.set(false);
    authState.moderator.set(true);
    expect(c['canReport']()).toBeFalse(); // staff
  });

  it('canModerateComment exige staff et non supprimé', () => {
    const c = build();
    expect(c['canModerateComment']()).toBeFalse();
    authState.moderator.set(true);
    expect(c['canModerateComment']()).toBeTrue();
    setComment({ isDeleted: true });
    expect(c['canModerateComment']()).toBeFalse();
  });

  // ===== vote up/down (PP-F2) =====

  it('vote avertit l utilisateur anonyme', async () => {
    const c = build();
    authState.logged.set(false);
    await c['vote']('up');
    expect(toaster.warning).toHaveBeenCalled();
    expect(reactionService.toggle).not.toHaveBeenCalled();
  });

  it('vote up applique la transition optimiste et appelle le service', async () => {
    const c = build({ comment: { id: 5, score: 2, myVote: 'none' } });
    await c['vote']('up');
    expect(reactionService.toggle).toHaveBeenCalledWith({ target: 'comment', targetId: 5, type: 'thumbs_up' });
    expect(c['view']().score).toBe(3);
    expect(c['view']().myVote).toBe('up');
  });

  it('re-voter le même sens annule, voter l opposé bascule', async () => {
    const c = build({ comment: { id: 5, score: 3, myVote: 'up' } });
    await c['vote']('up'); // annulation
    expect(c['view']().score).toBe(2);
    expect(c['view']().myVote).toBe('none');

    await c['vote']('down'); // bascule depuis none puis depuis up
    expect(reactionService.toggle).toHaveBeenCalledWith({ target: 'comment', targetId: 5, type: 'thumbs_down' });
    expect(c['view']().score).toBe(1);
    expect(c['view']().myVote).toBe('down');
  });

  it('vote restaure l état précédent en cas d échec réseau', async () => {
    const c = build({ comment: { id: 5, score: 2, myVote: 'none' } });
    reactionService.toggle.and.returnValue(throwError(() => ({ error: { message: 'vote-fail' } })));
    await c['vote']('up');
    expect(c['view']().score).toBe(2); // rollback
    expect(c['view']().myVote).toBe('none');
    expect(toaster.error).toHaveBeenCalledWith('vote-fail');
    expect(c['voting']()).toBeFalse();
  });

  it('le patch optimiste est réinitialisé quand le thread fournit un nouveau commentaire', async () => {
    const c = build({ comment: { id: 5, score: 2, myVote: 'none' } });
    await c['vote']('up');
    expect(c['view']().score).toBe(3);
    setComment({ id: 5, score: 10, myVote: 'up' }); // reload : vérité serveur
    expect(c['view']().score).toBe(10);
  });

  // ===== masquage =====

  it('toggleHide ouvre la modale motif quand non masqué', () => {
    const c = build({ comment: { id: 5, isHidden: false } });
    c['toggleHide']();
    expect(c['hideModalOpen']()).toBeTrue();
    c['cancelHide']();
    expect(c['hideModalOpen']()).toBeFalse();
  });

  it('toggleHide réaffiche immédiatement quand masqué', async () => {
    const c = build({ comment: { id: 5, isHidden: true } });
    const changed = jasmine.createSpy('changed');
    c.changed.subscribe(changed);
    await c['toggleHide']();
    expect(moderation.unhideComment).toHaveBeenCalledWith(5);
    expect(toaster.success).toHaveBeenCalled();
    expect(changed).toHaveBeenCalled();
  });

  it('confirmHide masque, émet changed et ferme la modale', async () => {
    const c = build({ comment: { id: 8 } });
    const changed = jasmine.createSpy('changed');
    c.changed.subscribe(changed);
    c['hideModalOpen'].set(true);
    await c['confirmHide']('spam');
    expect(moderation.hideComment).toHaveBeenCalledWith(8, 'spam');
    expect(changed).toHaveBeenCalled();
    expect(c['hideModalOpen']()).toBeFalse();
  });

  it('confirmHide no-op si la modale est fermée', async () => {
    const c = build();
    await c['confirmHide']('x');
    expect(moderation.hideComment).not.toHaveBeenCalled();
  });

  // ===== signalement =====

  it('openReport / confirmReport / cancelReport', async () => {
    const c = build({ comment: { id: 3 } });
    c['openReport']();
    expect(c['reportModalOpen']()).toBeTrue();
    await c['confirmReport']('abuse');
    expect(moderation.reportComment).toHaveBeenCalledWith(3, 'abuse');
    expect(toaster.success).toHaveBeenCalled();
    expect(c['reportModalOpen']()).toBeFalse();
    c['openReport']();
    c['cancelReport']();
    expect(c['reportModalOpen']()).toBeFalse();
  });

  it('confirmReport remonte l erreur', async () => {
    const c = build({ comment: { id: 3 } });
    c['reportModalOpen'].set(true);
    moderation.reportComment.and.returnValue(throwError(() => ({ error: { message: 'rep-fail' } })));
    await c['confirmReport']('x');
    expect(toaster.error).toHaveBeenCalledWith('rep-fail');
    expect(c['reporting']()).toBeFalse();
  });

  it('confirmReport no-op si la modale est fermée', async () => {
    const c = build();
    await c['confirmReport']('x');
    expect(moderation.reportComment).not.toHaveBeenCalled();
  });

  // ===== édition =====

  it('startEdit / cancelEdit pilotent le buffer', () => {
    const c = build({ comment: { id: 9, bodyMarkdown: 'orig' } });
    c['startEdit']();
    expect(c['editing']()).toBeTrue();
    expect(c['editDraft']()).toBe('orig');
    c['cancelEdit']();
    expect(c['editing']()).toBeFalse();
    expect(c['editDraft']()).toBe('');
  });

  it('onEditInput alimente le buffer d édition', () => {
    const c = build();
    c['onEditInput']({ target: { value: 'edited text' } } as unknown as Event);
    expect(c['editDraft']()).toBe('edited text');
  });

  it('submitEdit met à jour puis émet changed', async () => {
    const c = build({ comment: { id: 9 } });
    const changed = jasmine.createSpy('changed');
    c.changed.subscribe(changed);
    c['startEdit']();
    c['editDraft'].set('edited');
    await c['submitEdit']();
    expect(commentService.update).toHaveBeenCalledWith(9, { bodyMarkdown: 'edited' });
    expect(c['editing']()).toBeFalse();
    expect(changed).toHaveBeenCalled();
  });

  it('submitEdit refuse un corps vide', async () => {
    const c = build();
    c['editDraft'].set('  ');
    await c['submitEdit']();
    expect(toaster.error).toHaveBeenCalled();
    expect(commentService.update).not.toHaveBeenCalled();
  });

  it('submitEdit remonte l erreur de mise à jour', async () => {
    const c = build({ comment: { id: 9 } });
    commentService.update.and.returnValue(throwError(() => ({ error: { message: 'edit-fail' } })));
    c['editDraft'].set('edited');
    await c['submitEdit']();
    expect(toaster.error).toHaveBeenCalledWith('edit-fail');
    expect(c['submitting']()).toBeFalse();
  });

  // ===== delete / accept =====

  it('deleteComment supprime et émet changed', async () => {
    const c = build({ comment: { id: 9 } });
    const changed = jasmine.createSpy('changed');
    c.changed.subscribe(changed);
    await c['deleteComment']();
    expect(commentService.delete).toHaveBeenCalledWith(9);
    expect(toaster.success).toHaveBeenCalled();
    expect(changed).toHaveBeenCalled();
  });

  it('deleteComment remonte l erreur', async () => {
    const c = build({ comment: { id: 9 } });
    commentService.delete.and.returnValue(throwError(() => ({ error: { message: 'del-fail' } })));
    await c['deleteComment']();
    expect(toaster.error).toHaveBeenCalledWith('del-fail');
  });

  it('acceptAnswer accepte la réponse et émet changed', async () => {
    const c = build({ comment: { id: 9 } });
    const changed = jasmine.createSpy('changed');
    c.changed.subscribe(changed);
    await c['acceptAnswer']();
    expect(topicService.acceptAnswer).toHaveBeenCalledWith(7, 9);
    expect(toaster.success).toHaveBeenCalled();
    expect(changed).toHaveBeenCalled();
  });

  it('acceptAnswer remonte l erreur', async () => {
    const c = build({ comment: { id: 9 } });
    topicService.acceptAnswer.and.returnValue(throwError(() => ({ error: { message: 'acc-fail' } })));
    await c['acceptAnswer']();
    expect(toaster.error).toHaveBeenCalledWith('acc-fail');
  });
});
