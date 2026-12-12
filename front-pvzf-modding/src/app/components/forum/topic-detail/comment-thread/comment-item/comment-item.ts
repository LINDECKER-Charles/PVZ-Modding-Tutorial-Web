import {
  ChangeDetectionStrategy,
  ChangeDetectorRef,
  Component,
  computed,
  inject,
  input,
  linkedSignal,
  output,
  signal,
} from '@angular/core';
import { DatePipe } from '@angular/common';
import { SafeHtml } from '@angular/platform-browser';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { TranslateModule, TranslateService } from '@ngx-translate/core';
import {
  CommentDto,
  CommentVote,
  TopicDetail,
  UserPreview,
} from '../../../../../models/forum/forum.model';
import { CommentService } from '../../../../../services/request/forum/comment.service';
import { ReactionService } from '../../../../../services/request/forum/reaction.service';
import { TopicService } from '../../../../../services/request/forum/topic.service';
import { ModerationService } from '../../../../../services/request/moderation/moderation.service';
import { AuthService } from '../../../../../services/request/auth.service';
import { ToastService } from '../../../../../services/toaster/toast.service';
import { MarkdownService } from '../../../../../services/forum/markdown.service';
import { ReactionBarComponent } from '../../reaction-bar/reaction-bar';
import { ModerationModalComponent } from '../../../../shared/moderation-modal/moderation-modal';
import { LocLinkPipe } from '../../../../../pipes/loc-link.pipe';
import { AvatarComponent } from '../../../../shared/avatar/avatar.component';
import { IconComponent } from '../../../../shared/icon/icon.component';
import { PvzfSpriteComponent } from '../../../../shared/pvzf-sprite/pvzf-sprite';
import { apiErrorMessage } from '../../../../../core/api-error';
import { InnerHtmlDirective } from '../../../../../directives/inner-html.directive';

/**
 * Affichage d'UN commentaire (racine ou réponse) : rendu (auteur, markdown),
 * édition inline, votes/réactions et actions (signaler, solution, supprimer,
 * masquer). Les mutations persistées sont signalées au thread parent via
 * `changed` (qui recharge la liste et propage), les réactions via
 * `reactionsChanged` (reload sans propagation), le bouton « répondre » via
 * `replyToggled` (le formulaire de réponse vit dans le thread).
 */
@Component({
  selector: 'app-comment-item',
  standalone: true,
  imports: [FormsModule, RouterLink, ReactionBarComponent, ModerationModalComponent, DatePipe, TranslateModule, LocLinkPipe, AvatarComponent, IconComponent, PvzfSpriteComponent, InnerHtmlDirective],
  templateUrl: './comment-item.html',
  styleUrls: ['./comment-item.css', '../comment-controls.css'],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class CommentItemComponent {
  private readonly md = inject(MarkdownService);
  private readonly auth = inject(AuthService);
  private readonly commentService = inject(CommentService);
  private readonly reactionService = inject(ReactionService);
  private readonly topicService = inject(TopicService);
  private readonly moderation = inject(ModerationService);
  private readonly toaster = inject(ToastService);
  private readonly cdr = inject(ChangeDetectorRef);
  private readonly translate = inject(TranslateService);

  readonly comment = input.required<CommentDto>();
  readonly topic = input.required<TopicDetail>();
  /** Commentaire racine (peut recevoir des réponses) ou réponse de niveau 1. */
  readonly root = input<boolean>(false);
  /** Slug de l'utilisateur courant (null si anonyme), résolu par le thread. */
  readonly currentUserSlug = input<string | null>(null);

  /** Mutation persistée (édition, suppression, solution, masquage) : le thread recharge et propage. */
  readonly changed = output<void>();
  /** Réactions modifiées : le thread recharge la liste sans propager au parent. */
  readonly reactionsChanged = output<void>();
  /** Clic « répondre » (racines uniquement) : le thread ouvre/ferme son formulaire. */
  readonly replyToggled = output<void>();

  /**
   * Patch optimiste du vote (score + myVote), réinitialisé dès que le thread
   * fournit un nouveau commentaire (reload) — la vérité serveur reprend la main.
   */
  private readonly votePatch = linkedSignal<CommentDto, Pick<CommentDto, 'score' | 'myVote'> | null>({
    source: this.comment,
    computation: () => null,
  });

  /** Vue rendue : commentaire fourni par le thread + patch de vote optimiste éventuel. */
  protected readonly view = computed<CommentDto>(() => {
    const patch = this.votePatch();
    return patch ? { ...this.comment(), ...patch } : this.comment();
  });

  /** Édition inline : formulaire ouvert + buffer de texte. */
  protected readonly editing = signal<boolean>(false);
  protected readonly editDraft = signal<string>('');
  protected readonly submitting = signal<boolean>(false);

  /** Vote up/down en vol (verrouille les boutons de vote). */
  protected readonly voting = signal<boolean>(false);

  /** Modale de masquage (motif) + masquage en vol. */
  protected readonly hideModalOpen = signal<boolean>(false);
  protected readonly hiding = signal<boolean>(false);

  /** Modale de signalement (motif) + signalement en vol. */
  protected readonly reportModalOpen = signal<boolean>(false);
  protected readonly reporting = signal<boolean>(false);

  protected readonly isQuestion = computed(() => this.topic().type === 'question');

  /** Staff MODÉRATEUR+ : voit le contenu réel d'un commentaire masqué + actions de masquage. */
  protected readonly isStaff = computed(() => this.auth.isModeratorSignal());

  /** Compte gelé : on masque les actions d'écriture (le back refuse de toute façon). */
  protected readonly isFrozen = computed(() => this.auth.isFrozenSignal());

  // --- Helpers d'affichage --------------------------------------------------

  protected displayName(author?: UserPreview | null): string {
    if (!author) return this.translate.instant('forum.topicDetail.unknownUser');
    return author.username?.trim() || author.slug;
  }

  protected readonly renderedBody = computed<SafeHtml>(() =>
    this.md.renderTrusted(this.view().bodyMarkdown ?? ''),
  );

  protected readonly isHidden = computed<boolean>(() => {
    const comment = this.view();
    return comment.isDeleted || !comment.bodyMarkdown;
  });

  /** Masqué par la modération (distinct du soft-delete). */
  protected readonly isModHidden = computed<boolean>(() => !!this.view().isHidden);

  /** Le corps est rendu si non masqué, ou si masqué mais l'utilisateur est staff (le back le renvoie). */
  protected readonly canShowBody = computed<boolean>(() => {
    const comment = this.view();
    if (comment.isDeleted) return false;
    if (this.isModHidden()) return this.isStaff() && !!comment.bodyMarkdown;
    return !!comment.bodyMarkdown;
  });

  // --- Gating ---------------------------------------------------------------

  /** Ownership : le slug auteur correspond à l'utilisateur courant. */
  protected readonly isOwner = computed<boolean>(() => {
    const slug = this.currentUserSlug();
    return slug !== null && slug === this.comment().author?.slug;
  });

  /** Éditer : auteur uniquement, et commentaire non supprimé. */
  protected readonly canEdit = computed<boolean>(() => !this.isHidden() && this.isOwner());

  /** Supprimer : auteur ou modérateur. */
  protected readonly canDelete = computed<boolean>(
    () => !this.isHidden() && (this.isOwner() || this.auth.isModerator()),
  );

  /** Marquer comme solution : question + (auteur du topic ou modérateur), racine non supprimée. */
  protected readonly canAcceptAnswer = computed<boolean>(() => {
    if (!this.isQuestion() || this.isHidden() || this.comment().parentCommentId) {
      return false;
    }
    const slug = this.currentUserSlug();
    const isTopicAuthor = slug !== null && slug === this.topic().author?.slug;
    return isTopicAuthor || this.auth.isModerator();
  });

  /** Masquer/Réafficher un commentaire : MODDER+, et commentaire non supprimé. */
  protected readonly canModerateComment = computed<boolean>(
    () => !this.view().isDeleted && this.isStaff(),
  );

  /**
   * Signaler un commentaire : connecté, non gelé, non supprimé, ni le sien, ni staff
   * (le staff dispose déjà des outils de modération).
   */
  protected readonly canReport = computed<boolean>(
    () =>
      this.auth.isLogged() &&
      !this.isFrozen() &&
      !this.isHidden() &&
      !this.isOwner() &&
      !this.isStaff(),
  );

  // --- Vote up/down (PP-F2) -------------------------------------------------

  /**
   * Up/down-vote avec mise à jour optimiste + rollback. Le serveur applique
   * l'exclusivité (up XOR down) et le toggle ; on reproduit la même transition
   * localement pour un feedback immédiat, puis on restaure l'état précédent en
   * cas d'échec réseau.
   */
  protected async vote(direction: 'up' | 'down'): Promise<void> {
    if (!this.auth.isLogged()) {
      this.toaster.warning(this.translate.instant('forum.reactions.loginToReact'));
      return;
    }
    if (this.voting()) return;

    const previous: Pick<CommentDto, 'score' | 'myVote'> = {
      score: this.view().score,
      myVote: this.view().myVote,
    };
    const next = CommentItemComponent.applyVote(previous, direction);

    this.voting.set(true);
    this.votePatch.set(next);

    try {
      await firstValueFrom(
        this.reactionService.toggle({
          target: 'comment',
          targetId: this.comment().id,
          type: direction === 'up' ? 'thumbs_up' : 'thumbs_down',
        }),
      );
    } catch (error) {
      console.error(error);
      this.votePatch.set(previous); // rollback
      this.toaster.error(apiErrorMessage(error) ?? this.translate.instant('forum.reactions.toggleError'));
    } finally {
      this.voting.set(false);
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

  // --- Édition inline ---------------------------------------------------------

  protected startEdit(): void {
    this.editing.set(true);
    this.editDraft.set(this.view().bodyMarkdown ?? '');
  }

  protected cancelEdit(): void {
    this.editing.set(false);
    this.editDraft.set('');
  }

  protected onEditInput(event: Event): void {
    this.editDraft.set((event.target as HTMLTextAreaElement).value);
  }

  protected async submitEdit(): Promise<void> {
    const body = this.editDraft().trim();
    if (!body) {
      this.toaster.error(this.translate.instant('forum.comments.emptyBody'));
      return;
    }

    this.submitting.set(true);

    try {
      await firstValueFrom(this.commentService.update(this.comment().id, { bodyMarkdown: body }));
      this.cancelEdit();
      this.changed.emit();
    } catch (error) {
      console.error(error);
      this.toaster.error(apiErrorMessage(error) ?? this.translate.instant('forum.comments.editError'));
    } finally {
      this.submitting.set(false);
      this.cdr.markForCheck();
    }
  }

  // --- Suppression / solution -------------------------------------------------

  protected async deleteComment(): Promise<void> {
    try {
      await firstValueFrom(this.commentService.delete(this.comment().id));
      this.toaster.success(this.translate.instant('forum.comments.deleteSuccess'));
      this.changed.emit();
    } catch (error) {
      console.error(error);
      this.toaster.error(apiErrorMessage(error) ?? this.translate.instant('forum.comments.deleteError'));
    }
  }

  protected async acceptAnswer(): Promise<void> {
    try {
      await firstValueFrom(this.topicService.acceptAnswer(this.topic().id, this.comment().id));
      this.toaster.success(this.translate.instant('forum.comments.acceptAnswerSuccess'));
      this.changed.emit();
    } catch (error) {
      console.error(error);
      this.toaster.error(apiErrorMessage(error) ?? this.translate.instant('forum.comments.acceptAnswerError'));
    }
  }

  // --- Masquage modération ----------------------------------------------------

  /** Réafficher immédiatement, ou ouvrir la modale motif pour masquer. */
  protected toggleHide(): void {
    if (this.view().isHidden) {
      void this.unhide();
    } else {
      this.hideModalOpen.set(true);
    }
  }

  protected cancelHide(): void {
    this.hideModalOpen.set(false);
  }

  protected async confirmHide(reason: string): Promise<void> {
    if (!this.hideModalOpen()) return;
    this.hiding.set(true);
    try {
      await firstValueFrom(this.moderation.hideComment(this.comment().id, reason));
      this.toaster.success(this.translate.instant('moderation.commentHidden'));
      this.changed.emit();
    } catch (error) {
      console.error(error);
      this.toaster.error(apiErrorMessage(error) ?? this.translate.instant('moderation.actionError'));
    } finally {
      this.hiding.set(false);
      this.hideModalOpen.set(false);
      this.cdr.markForCheck();
    }
  }

  private async unhide(): Promise<void> {
    try {
      await firstValueFrom(this.moderation.unhideComment(this.comment().id));
      this.toaster.success(this.translate.instant('moderation.commentUnhidden'));
      this.changed.emit();
    } catch (error) {
      console.error(error);
      this.toaster.error(apiErrorMessage(error) ?? this.translate.instant('moderation.actionError'));
    }
  }

  // --- Signalement ------------------------------------------------------------

  protected openReport(): void {
    this.reportModalOpen.set(true);
  }

  protected cancelReport(): void {
    this.reportModalOpen.set(false);
  }

  protected async confirmReport(reason: string): Promise<void> {
    if (!this.reportModalOpen()) return;
    this.reporting.set(true);
    try {
      await firstValueFrom(this.moderation.reportComment(this.comment().id, reason));
      this.toaster.success(this.translate.instant('forum.comments.reportSuccess'));
      this.reportModalOpen.set(false);
    } catch (error) {
      console.error(error);
      this.toaster.error(apiErrorMessage(error) ?? this.translate.instant('forum.comments.reportError'));
    } finally {
      this.reporting.set(false);
      this.cdr.markForCheck();
    }
  }
}
