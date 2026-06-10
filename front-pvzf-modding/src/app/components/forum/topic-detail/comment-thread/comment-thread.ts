import {
  ChangeDetectionStrategy,
  ChangeDetectorRef,
  Component,
  EventEmitter,
  Input,
  OnInit,
  Output,
  computed,
  inject,
  signal,
} from '@angular/core';
import { DatePipe, NgTemplateOutlet } from '@angular/common';
import { SafeHtml } from '@angular/platform-browser';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { TranslateModule, TranslateService } from '@ngx-translate/core';
import {
  CommentDto,
  CommentSort,
  CommentVote,
  CreateCommentRequest,
  TopicDetail,
  UserPreview,
} from '../../../../models/forum/forum.model';
import { CommentService } from '../../../../services/request/forum/comment.service';
import { ReactionService } from '../../../../services/request/forum/reaction.service';
import { TopicService } from '../../../../services/request/forum/topic.service';
import { ModerationService } from '../../../../services/request/moderation/moderation.service';
import { UserRequestService } from '../../../../services/request/user/user-request.service';
import { AuthService } from '../../../../services/request/auth.service';
import { ToastService } from '../../../../services/toaster/toast.service';
import { MarkdownService } from '../../../../services/forum/markdown.service';
import { ReactionBarComponent } from '../reaction-bar/reaction-bar';
import { ImageUploadComponent } from '../../../shared/image-upload/image-upload';
import { ModerationModalComponent } from '../../../shared/moderation-modal/moderation-modal';
import { UploadedImage } from '../../../../services/request/forum/forum-media.service';
import { LocLinkPipe } from '../../../../pipes/loc-link.pipe';
import { AvatarComponent } from '../../../shared/avatar/avatar.component';
import { IconComponent } from '../../../shared/icon/icon.component';
import { apiErrorMessage } from '../../../../core/api-error';

@Component({
  selector: 'app-comment-thread',
  standalone: true,
  imports: [FormsModule, RouterLink, ReactionBarComponent, ImageUploadComponent, ModerationModalComponent, NgTemplateOutlet, DatePipe, TranslateModule, LocLinkPipe, AvatarComponent, IconComponent],
  templateUrl: './comment-thread.html',
  styleUrl: './comment-thread.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class CommentThreadComponent implements OnInit {
  protected readonly md = inject(MarkdownService);
  protected readonly auth = inject(AuthService);
  private readonly commentService = inject(CommentService);
  private readonly reactionService = inject(ReactionService);
  private readonly topicService = inject(TopicService);
  private readonly moderation = inject(ModerationService);
  private readonly userRequest = inject(UserRequestService);
  private readonly toaster = inject(ToastService);
  private readonly cdr = inject(ChangeDetectorRef);
  private readonly translate = inject(TranslateService);

  @Input({ required: true }) topic!: TopicDetail;
  @Output() changed = new EventEmitter<void>();

  /** Taille de page pour le chargement des fils de commentaires racines. */
  private static readonly PAGE_SIZE = 20;

  protected readonly comments = signal<CommentDto[]>([]);
  protected readonly loading = signal<boolean>(false);
  protected readonly loadingMore = signal<boolean>(false);
  protected readonly submitting = signal<boolean>(false);

  /** Nombre total de fils racines côté serveur (pour le « charger plus »). */
  protected readonly total = signal<number>(0);

  /** Offset de la prochaine page à charger. */
  private offset = 0;

  /** Reste-t-il des fils racines à charger ? */
  protected readonly hasMore = computed(() => this.comments().length < this.total());

  /**
   * Critère de tri courant (Top | Newest). Transmis au back via `sort` ; tant
   * que l'endpoint l'ignore, le rendu reste cohérent (ordre serveur par défaut).
   */
  protected readonly sort = signal<CommentSort>('Top');

  /** Slug de l'utilisateur courant (null si anonyme), résolu via UserRequestService. */
  private readonly currentUserSlug = signal<string | null>(null);

  /** Brouillons des formulaires de réponse, indexés par id du commentaire racine. */
  protected readonly replyDrafts = signal<Record<number, string>>({});
  protected readonly openReplyFor = signal<number | null>(null);

  /** Édition inline : id du commentaire en cours d'édition + buffer de texte. */
  protected readonly editingId = signal<number | null>(null);
  protected readonly editDraft = signal<string>('');

  protected readonly rootDraft = signal<string>('');

  /** Panneau d'upload d'image ouvert : 'root' | id du commentaire (réponse) | null. */
  protected readonly imagePanelFor = signal<'root' | number | null>(null);

  protected readonly isQuestion = computed(() => this.topic.type === 'question');

  /** Staff MODÉRATEUR+ : voit le contenu réel d'un commentaire masqué + actions de masquage. */
  protected readonly isStaff = computed(() => this.auth.isModeratorSignal());

  /** Compte gelé : on masque les composers (le back refuse de toute façon). */
  protected readonly isFrozen = computed(() => this.auth.isFrozenSignal());

  /** Id du commentaire en attente de confirmation de masquage (modale motif). */
  protected readonly hideTargetId = signal<number | null>(null);
  /** Masquage en vol (verrouille la modale). */
  protected readonly hiding = signal<boolean>(false);

  /** Id du commentaire en attente de confirmation de signalement (modale motif). */
  protected readonly reportTargetId = signal<number | null>(null);
  /** Signalement en vol (verrouille la modale). */
  protected readonly reporting = signal<boolean>(false);

  /** Id du commentaire dont le vote up/down est en cours (verrouille ses boutons). */
  protected readonly votingId = signal<number | null>(null);

  async ngOnInit(): Promise<void> {
    if (this.auth.isLogged()) {
      try {
        const user = await firstValueFrom(this.userRequest.getUser());
        this.currentUserSlug.set(user.slug ?? null);
      } catch (error) {
        console.error(error);
      }
    }
    await this.reload();
  }

  /** Recharge depuis la première page (réinitialise la pagination). */
  public async reload(): Promise<void> {
    this.loading.set(true);
    this.offset = 0;

    try {
      const page = await firstValueFrom(
        this.commentService.listForTopic(this.topic.id, CommentThreadComponent.PAGE_SIZE, 0, this.sort()),
      );
      this.comments.set(page.items);
      this.total.set(page.total);
      this.offset = page.items.length;
    } catch (error) {
      console.error(error);
      this.toaster.error(apiErrorMessage(error) ?? this.translate.instant('forum.comments.loadError'));
    } finally {
      this.loading.set(false);
      this.cdr.markForCheck();
    }
  }

  /** Charge la page suivante de fils racines et l'ajoute à la liste courante. */
  protected async loadMore(): Promise<void> {
    if (this.loadingMore() || !this.hasMore()) return;
    this.loadingMore.set(true);

    try {
      const page = await firstValueFrom(
        this.commentService.listForTopic(this.topic.id, CommentThreadComponent.PAGE_SIZE, this.offset, this.sort()),
      );
      this.comments.update((current) => [...current, ...page.items]);
      this.total.set(page.total);
      this.offset += page.items.length;
    } catch (error) {
      console.error(error);
      this.toaster.error(apiErrorMessage(error) ?? this.translate.instant('forum.comments.loadError'));
    } finally {
      this.loadingMore.set(false);
      this.cdr.markForCheck();
    }
  }

  /** Change le tri et recharge depuis la première page (no-op si inchangé). */
  protected setSort(sort: CommentSort): void {
    if (this.sort() === sort) return;
    this.sort.set(sort);
    void this.reload();
  }

  // --- Helpers d'affichage --------------------------------------------------

  protected displayName(author?: UserPreview | null): string {
    if (!author) return this.translate.instant('forum.topicDetail.unknownUser');
    return author.username?.trim() || author.slug;
  }

  protected renderBody(comment: CommentDto): SafeHtml {
    return this.md.renderTrusted(comment.bodyMarkdown ?? '');
  }

  protected isHidden(comment: CommentDto): boolean {
    return comment.isDeleted || !comment.bodyMarkdown;
  }

  /** Masqué par la modération (distinct du soft-delete). */
  protected isModHidden(comment: CommentDto): boolean {
    return !!comment.isHidden;
  }

  /** Le corps est rendu si non masqué, ou si masqué mais l'utilisateur est staff (le back le renvoie). */
  protected canShowBody(comment: CommentDto): boolean {
    if (comment.isDeleted) return false;
    if (this.isModHidden(comment)) return this.isStaff() && !!comment.bodyMarkdown;
    return !!comment.bodyMarkdown;
  }

  // --- Gating ---------------------------------------------------------------

  /** Ownership : le slug auteur correspond à l'utilisateur courant. */
  protected isOwner(comment: CommentDto): boolean {
    const slug = this.currentUserSlug();
    return slug !== null && slug === comment.author?.slug;
  }

  /** Éditer : auteur uniquement, et commentaire non supprimé. */
  protected canEdit(comment: CommentDto): boolean {
    return !this.isHidden(comment) && this.isOwner(comment);
  }

  /** Supprimer : auteur ou modérateur. */
  protected canDelete(comment: CommentDto): boolean {
    return !this.isHidden(comment) && (this.isOwner(comment) || this.auth.isModerator());
  }

  /** Marquer comme solution : question + (auteur du topic ou modérateur), racine non supprimée. */
  protected canAcceptAnswer(comment: CommentDto): boolean {
    if (!this.isQuestion() || this.isHidden(comment) || comment.parentCommentId) {
      return false;
    }
    const slug = this.currentUserSlug();
    const isTopicAuthor = slug !== null && slug === this.topic.author?.slug;
    return isTopicAuthor || this.auth.isModerator();
  }

  /** Masquer/Réafficher un commentaire : MODDER+, et commentaire non supprimé. */
  protected canModerateComment(comment: CommentDto): boolean {
    return !comment.isDeleted && this.isStaff();
  }

  /**
   * Signaler un commentaire : connecté, non gelé, non supprimé, ni le sien, ni staff
   * (le staff dispose déjà des outils de modération).
   */
  protected canReport(comment: CommentDto): boolean {
    return (
      this.auth.isLogged() &&
      !this.isFrozen() &&
      !this.isHidden(comment) &&
      !this.isOwner(comment) &&
      !this.isStaff()
    );
  }

  // --- Masquage modération --------------------------------------------------

  /** Réafficher immédiatement, ou ouvrir la modale motif pour masquer. */
  protected toggleHide(comment: CommentDto): void {
    if (comment.isHidden) {
      void this.unhideComment(comment);
    } else {
      this.hideTargetId.set(comment.id);
    }
  }

  protected cancelHide(): void {
    this.hideTargetId.set(null);
  }

  protected async confirmHide(reason: string): Promise<void> {
    const id = this.hideTargetId();
    if (id == null) return;
    this.hiding.set(true);
    try {
      await firstValueFrom(this.moderation.hideComment(id, reason));
      this.toaster.success(this.translate.instant('moderation.commentHidden'));
      await this.reload();
      this.changed.emit();
    } catch (error) {
      console.error(error);
      this.toaster.error(apiErrorMessage(error) ?? this.translate.instant('moderation.actionError'));
    } finally {
      this.hiding.set(false);
      this.hideTargetId.set(null);
      this.cdr.markForCheck();
    }
  }

  // --- Signalement ----------------------------------------------------------

  protected openReport(comment: CommentDto): void {
    this.reportTargetId.set(comment.id);
  }

  protected cancelReport(): void {
    this.reportTargetId.set(null);
  }

  protected async confirmReport(reason: string): Promise<void> {
    const id = this.reportTargetId();
    if (id == null) return;
    this.reporting.set(true);
    try {
      await firstValueFrom(this.moderation.reportComment(id, reason));
      this.toaster.success(this.translate.instant('forum.comments.reportSuccess'));
      this.reportTargetId.set(null);
    } catch (error) {
      console.error(error);
      this.toaster.error(apiErrorMessage(error) ?? this.translate.instant('forum.comments.reportError'));
    } finally {
      this.reporting.set(false);
      this.cdr.markForCheck();
    }
  }

  private async unhideComment(comment: CommentDto): Promise<void> {
    try {
      await firstValueFrom(this.moderation.unhideComment(comment.id));
      this.toaster.success(this.translate.instant('moderation.commentUnhidden'));
      await this.reload();
      this.changed.emit();
    } catch (error) {
      console.error(error);
      this.toaster.error(apiErrorMessage(error) ?? this.translate.instant('moderation.actionError'));
    }
  }

  // --- Mutations ------------------------------------------------------------

  protected toggleReply(commentId: number): void {
    this.openReplyFor.update((current) => (current === commentId ? null : commentId));
  }

  // --- Vote up/down (PP-F2) -------------------------------------------------

  /**
   * Up/down-vote d'un commentaire avec mise à jour optimiste + rollback.
   * Le serveur applique l'exclusivité (up XOR down) et le toggle ; on reproduit
   * la même transition localement pour un feedback immédiat, puis on restaure
   * l'état précédent en cas d'échec réseau.
   */
  protected async vote(comment: CommentDto, direction: 'up' | 'down'): Promise<void> {
    if (!this.auth.isLogged()) {
      this.toaster.warning(this.translate.instant('forum.reactions.loginToReact'));
      return;
    }
    if (this.votingId() !== null) return;

    const previous: Pick<CommentDto, 'score' | 'myVote'> = {
      score: comment.score,
      myVote: comment.myVote,
    };
    const next = CommentThreadComponent.applyVote(previous, direction);

    this.votingId.set(comment.id);
    this.patchComment(comment.id, next);

    try {
      await firstValueFrom(
        this.reactionService.toggle({
          target: 'comment',
          targetId: comment.id,
          type: direction === 'up' ? 'thumbs_up' : 'thumbs_down',
        }),
      );
    } catch (error) {
      console.error(error);
      this.patchComment(comment.id, previous); // rollback
      this.toaster.error(apiErrorMessage(error) ?? this.translate.instant('forum.reactions.toggleError'));
    } finally {
      this.votingId.set(null);
      this.cdr.markForCheck();
    }
  }

  /**
   * Transition de vote (exclusif + toggle) appliquée à l'état local, miroir de
   * la logique serveur : re-cliquer le même sens l'annule ; voter l'opposé bascule.
   */
  private static applyVote(
    state: Pick<CommentDto, 'score' | 'myVote'>,
    direction: 'up' | 'down',
  ): Pick<CommentDto, 'score' | 'myVote'> {
    const target: CommentVote = direction;
    if (state.myVote === target) {
      // Annulation.
      return { score: state.score + (target === 'up' ? -1 : 1), myVote: 'none' };
    }
    // Retire l'éventuel vote opposé (+/-1) puis applique le nouveau (+/-1).
    const removed = state.myVote === 'up' ? -1 : state.myVote === 'down' ? 1 : 0;
    const added = target === 'up' ? 1 : -1;
    return { score: state.score + removed + added, myVote: target };
  }

  /** Met à jour immutablement un commentaire (racine ou réponse) par id. */
  private patchComment(id: number, patch: Partial<CommentDto>): void {
    this.comments.update((roots) =>
      roots.map((root) => {
        if (root.id === id) return { ...root, ...patch };
        if (root.replies.some((r) => r.id === id)) {
          return {
            ...root,
            replies: root.replies.map((r) => (r.id === id ? { ...r, ...patch } : r)),
          };
        }
        return root;
      }),
    );
  }

  protected onReplyInput(commentId: number, event: Event): void {
    const value = (event.target as HTMLTextAreaElement).value;
    this.replyDrafts.update((drafts) => ({ ...drafts, [commentId]: value }));
  }

  protected replyValue(commentId: number): string {
    return this.replyDrafts()[commentId] ?? '';
  }

  protected onRootInput(event: Event): void {
    this.rootDraft.set((event.target as HTMLTextAreaElement).value);
  }

  protected onEditInput(event: Event): void {
    this.editDraft.set((event.target as HTMLTextAreaElement).value);
  }

  // --- Insertion d'image (markdown) -----------------------------------------

  protected toggleImagePanel(target: 'root' | number): void {
    this.imagePanelFor.update((current) => (current === target ? null : target));
  }

  /** Insère `![alt](url)` dans le brouillon racine ou de réponse ciblé. */
  protected onImageUploaded(target: 'root' | number, image: UploadedImage): void {
    const alt = (image.alt ?? '').replace(/[[\]]/g, '').trim();
    const snippet = `![${alt}](${image.url})`;
    if (target === 'root') {
      this.rootDraft.update((d) => this.appendSnippet(d, snippet));
    } else {
      this.replyDrafts.update((drafts) => ({
        ...drafts,
        [target]: this.appendSnippet(drafts[target] ?? '', snippet),
      }));
    }
    this.imagePanelFor.set(null);
  }

  private appendSnippet(current: string, snippet: string): string {
    return current.trim().length === 0 ? snippet : `${current.replace(/\s*$/, '')}\n\n${snippet}\n`;
  }

  protected async submitRoot(): Promise<void> {
    if (this.topic.isLocked) return;
    const body = this.rootDraft().trim();
    if (!this.assertBody(body)) return;

    await this.create({ bodyMarkdown: body }, () => this.rootDraft.set(''));
  }

  protected async submitReply(parentCommentId: number): Promise<void> {
    if (this.topic.isLocked) return;
    const body = this.replyValue(parentCommentId).trim();
    if (!this.assertBody(body)) return;

    await this.create({ bodyMarkdown: body, parentCommentId }, () => {
      this.replyDrafts.update((drafts) => ({ ...drafts, [parentCommentId]: '' }));
      this.openReplyFor.set(null);
    });
  }

  private async create(req: CreateCommentRequest, onSuccess: () => void): Promise<void> {
    if (!this.auth.isLogged()) {
      this.toaster.warning(this.translate.instant('forum.comments.loginToComment'));
      return;
    }

    this.submitting.set(true);

    try {
      await firstValueFrom(this.commentService.create(this.topic.id, req));
      onSuccess();
      await this.reload();
      this.changed.emit();
    } catch (error) {
      console.error(error);
      this.toaster.error(apiErrorMessage(error) ?? this.translate.instant('forum.comments.submitError'));
    } finally {
      this.submitting.set(false);
      this.cdr.markForCheck();
    }
  }

  protected startEdit(comment: CommentDto): void {
    this.editingId.set(comment.id);
    this.editDraft.set(comment.bodyMarkdown ?? '');
  }

  protected cancelEdit(): void {
    this.editingId.set(null);
    this.editDraft.set('');
  }

  protected async submitEdit(comment: CommentDto): Promise<void> {
    const body = this.editDraft().trim();
    if (!this.assertBody(body)) return;

    this.submitting.set(true);

    try {
      await firstValueFrom(this.commentService.update(comment.id, { bodyMarkdown: body }));
      this.cancelEdit();
      await this.reload();
      this.changed.emit();
    } catch (error) {
      console.error(error);
      this.toaster.error(apiErrorMessage(error) ?? this.translate.instant('forum.comments.editError'));
    } finally {
      this.submitting.set(false);
      this.cdr.markForCheck();
    }
  }

  protected async deleteComment(comment: CommentDto): Promise<void> {
    try {
      await firstValueFrom(this.commentService.delete(comment.id));
      this.toaster.success(this.translate.instant('forum.comments.deleteSuccess'));
      await this.reload();
      this.changed.emit();
    } catch (error) {
      console.error(error);
      this.toaster.error(apiErrorMessage(error) ?? this.translate.instant('forum.comments.deleteError'));
    }
  }

  protected async acceptAnswer(comment: CommentDto): Promise<void> {
    try {
      await firstValueFrom(this.topicService.acceptAnswer(this.topic.id, comment.id));
      this.toaster.success(this.translate.instant('forum.comments.acceptAnswerSuccess'));
      await this.reload();
      this.changed.emit();
    } catch (error) {
      console.error(error);
      this.toaster.error(apiErrorMessage(error) ?? this.translate.instant('forum.comments.acceptAnswerError'));
    }
  }

  private assertBody(body: string): boolean {
    if (!body) {
      this.toaster.error(this.translate.instant('forum.comments.emptyBody'));
      return false;
    }
    return true;
  }
}
