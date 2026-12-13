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
import { FormsModule } from '@angular/forms';
import { firstValueFrom } from 'rxjs';
import { TranslateModule, TranslateService } from '@ngx-translate/core';
import {
  CommentDto,
  CommentSort,
  CreateCommentRequest,
  TopicDetail,
} from '../../../../models/forum/forum.model';
import { CommentService } from '../../../../services/request/forum/comment.service';
import { UserRequestService } from '../../../../services/request/user/user-request.service';
import { AuthService } from '../../../../services/request/auth.service';
import { reloadOnViewerChange } from '../../../../services/request/viewer-reload';
import { ToastService } from '../../../../services/toaster/toast.service';
import { ImageUploadComponent } from '../../../shared/image-upload/image-upload';
import { UploadedImage } from '../../../../services/request/forum/forum-media.service';
import { PvzfSpriteComponent } from '../../../shared/pvzf-sprite/pvzf-sprite';
import { CommentItemComponent } from './comment-item/comment-item';
import { apiErrorMessage } from '../../../../core/api-error';
import { firstValueSync } from '../../../../services/utils/first-value-sync';

/**
 * Fil de commentaires d'un topic : liste paginée + tri, formulaires de
 * création (racine + réponse) et orchestration des événements remontés par
 * `app-comment-item` (l'affichage et les actions d'UN commentaire vivent dans
 * le sous-composant).
 */
@Component({
  selector: 'app-comment-thread',
  standalone: true,
  imports: [FormsModule, ImageUploadComponent, TranslateModule, PvzfSpriteComponent, CommentItemComponent],
  templateUrl: './comment-thread.html',
  styleUrls: ['./comment-thread.css', './comment-controls.css'],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class CommentThreadComponent implements OnInit {
  protected readonly auth = inject(AuthService);
  private readonly commentService = inject(CommentService);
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

  /** Slug de l'utilisateur courant (null si anonyme), transmis aux comment-item. */
  protected readonly currentUserSlug = signal<string | null>(null);
  private currentUserRequest: Promise<void> | null = null;

  /**
   * Votes, réactions et commentaires modifiables dépendent du lecteur : le fil est revalidé
   * en arrière-plan quand il change et, sur un chargement direct, quand la première page
   * vient du rendu SSR anonyme (cache de transfert).
   */
  private readonly viewer = reloadOnViewerChange(() => this.load({ background: true }));
  private loadToken = 0;

  /** Brouillons des formulaires de réponse, indexés par id du commentaire racine. */
  protected readonly replyDrafts = signal<Record<number, string>>({});
  protected readonly openReplyFor = signal<number | null>(null);

  protected readonly rootDraft = signal<string>('');

  /** Panneau d'upload d'image ouvert : 'root' | id du commentaire (réponse) | null. */
  protected readonly imagePanelFor = signal<'root' | number | null>(null);

  /** Compte gelé : on masque les composers (le back refuse de toute façon). */
  protected readonly isFrozen = computed(() => this.auth.isFrozenSignal());

  async ngOnInit(): Promise<void> {
    await this.load({ initial: true });
  }

  /** Recharge depuis la première page (réinitialise la pagination). */
  public async reload(): Promise<void> {
    await this.load({});
  }

  /**
   * `initial` : premier chargement, éventuellement servi par le cache de transfert SSR (tout
   * autre chargement le contourne). `background` : revalidation sans état de chargement.
   */
  private async load({ initial = false, background = false }: { initial?: boolean; background?: boolean }): Promise<void> {
    const token = ++this.loadToken;
    const { logged } = this.viewer.capture({ ssrSnapshot: initial });
    this.syncCurrentUser(logged);
    if (!background) this.loading.set(true);

    try {
      // Sans céder la main si la page vient du cache de transfert (cf. firstValueSync).
      const pending = firstValueSync(
        this.commentService.listForTopic(this.topic.id, CommentThreadComponent.PAGE_SIZE, 0, this.sort(), !initial),
      );
      const page = pending instanceof Promise ? await pending : pending;
      if (token !== this.loadToken) return;
      this.comments.set(page.items);
      this.total.set(page.total);
      this.offset = page.items.length;
    } catch (error) {
      if (token !== this.loadToken) return;
      console.error(error);
      this.toaster.error(apiErrorMessage(error) ?? this.translate.instant('forum.comments.loadError'));
    } finally {
      if (token === this.loadToken) {
        this.loading.set(false);
        this.cdr.markForCheck();
      }
    }
  }

  /** Slug du lecteur connecté (commentaires modifiables) ; remis à zéro hors session. */
  private syncCurrentUser(logged: boolean): void {
    if (!logged) {
      this.currentUserSlug.set(null);
      return;
    }
    if (this.currentUserSlug() !== null || this.currentUserRequest) return;
    this.currentUserRequest = firstValueFrom(this.userRequest.getUser())
      .then((user) => this.currentUserSlug.set(user.slug ?? null))
      .catch((error: unknown) => console.error(error))
      .finally(() => (this.currentUserRequest = null));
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

  /**
   * Mutation persistée dans un comment-item (édition, suppression, solution,
   * masquage) : recharge le fil puis propage au parent (compteurs du topic).
   */
  protected async onItemChanged(): Promise<void> {
    await this.reload();
    this.changed.emit();
  }

  // --- Formulaires de réponse / composer racine -------------------------------

  protected toggleReply(commentId: number): void {
    this.openReplyFor.update((current) => (current === commentId ? null : commentId));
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

  // --- Création ---------------------------------------------------------------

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

  private assertBody(body: string): boolean {
    if (!body) {
      this.toaster.error(this.translate.instant('forum.comments.emptyBody'));
      return false;
    }
    return true;
  }
}
