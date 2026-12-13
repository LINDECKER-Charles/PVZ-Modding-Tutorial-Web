import {
  ChangeDetectionStrategy,
  ChangeDetectorRef,
  Component,
  OnDestroy,
  OnInit,
  computed,
  inject,
  signal,
} from '@angular/core';
import { DatePipe } from '@angular/common';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { TranslateModule, TranslateService } from '@ngx-translate/core';
import { TopicDetail, UserPreview, VoteValue } from '../../../models/forum/forum.model';
import { TopicService } from '../../../services/request/forum/topic.service';
import { ModerationService } from '../../../services/request/moderation/moderation.service';
import { UserRequestService } from '../../../services/request/user/user-request.service';
import { AuthService } from '../../../services/request/auth.service';
import { reloadOnViewerChange } from '../../../services/request/viewer-reload';
import { ToastService } from '../../../services/toaster/toast.service';
import { MarkdownService } from '../../../services/forum/markdown.service';
import { ReactionBarComponent } from './reaction-bar/reaction-bar';
import { CommentThreadComponent } from './comment-thread/comment-thread';
import { TranslationSwitcherComponent } from '../../shared/translation-switcher/translation-switcher';
import { ModerationModalComponent } from '../../shared/moderation-modal/moderation-modal';
import { LocLinkPipe } from '../../../pipes/loc-link.pipe';
import { CategoryLabelPipe } from '../../../pipes/category-label.pipe';
import { firstValueSync } from '../../../services/utils/first-value-sync';
import { LanguageService } from '../../../services/core/language';
import { ContentSeoService, firstMarkdownImage } from '../../../services/meta/content-seo.service';
import { AvatarComponent } from '../../shared/avatar/avatar.component';
import { IconComponent } from '../../shared/icon/icon.component';
import { PvzfSpriteComponent } from '../../shared/pvzf-sprite/pvzf-sprite';
import { apiErrorMessage, apiErrorStatus } from '../../../core/api-error';
import { InnerHtmlDirective } from '../../../directives/inner-html.directive';

@Component({
  selector: 'app-topic-detail',
  standalone: true,
  imports: [RouterLink, DatePipe, ReactionBarComponent, CommentThreadComponent, TranslateModule, TranslationSwitcherComponent, ModerationModalComponent, LocLinkPipe, CategoryLabelPipe, AvatarComponent, IconComponent, PvzfSpriteComponent, InnerHtmlDirective],
  templateUrl: './topic-detail.html',
  styleUrl: './topic-detail.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class TopicDetailComponent implements OnInit, OnDestroy {
  protected readonly md = inject(MarkdownService);
  protected readonly auth = inject(AuthService);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly topicService = inject(TopicService);
  private readonly moderation = inject(ModerationService);
  private readonly userRequest = inject(UserRequestService);
  private readonly toaster = inject(ToastService);
  private readonly cdr = inject(ChangeDetectorRef);
  private readonly translate = inject(TranslateService);
  private readonly language = inject(LanguageService);
  private readonly contentSeo = inject(ContentSeoService);

  protected readonly topic = signal<TopicDetail | null>(null);
  protected readonly loading = signal<boolean>(true);
  protected readonly notFound = signal<boolean>(false);
  protected readonly mutating = signal<boolean>(false);

  /** État de vote local (optimiste) découplé de l'objet topic rechargé. */
  protected readonly score = signal<number>(0);
  protected readonly myVote = signal<VoteValue | null>(null);
  /** Anti-rebond : empêche les requêtes de vote concurrentes. */
  protected readonly voting = signal<boolean>(false);

  /** Id de l'extrait dont le code vient d'être copié (feedback « Copié »). */
  protected readonly copiedId = signal<number | null>(null);
  /** Message annoncé via `aria-live` après une copie. */
  protected readonly copyStatus = signal<string>('');

  private copyResetTimer: ReturnType<typeof setTimeout> | null = null;

  private readonly slug = signal<string>('');
  private readonly currentUserSlug = signal<string | null>(null);
  private currentUserRequest: Promise<void> | null = null;

  /**
   * Vote, favori, réactions et propriété dépendent du lecteur : la fiche est revalidée quand
   * il change (session restaurée après l'hydratation, connexion, déconnexion) et, sur un
   * chargement direct, quand la réponse vient du rendu SSR anonyme (cache de transfert).
   */
  private readonly viewer = reloadOnViewerChange(() => this.loadTopic(false));
  private loadToken = 0;

  protected readonly bodyHtml = computed(() => {
    const t = this.topic();
    return t ? this.md.renderTrusted(t.bodyMarkdown) : '';
  });

  /** Snippets triés par `order` croissant pour un rendu stable. */
  protected readonly sortedSnippets = computed(() => {
    const t = this.topic();
    return t ? [...t.snippets].sort((a, b) => a.order - b.order) : [];
  });

  /** Le contrôle de vote n'est proposé que sur les questions (type connu). */
  protected readonly showVote = computed(() => this.topic()?.type === 'question');

  protected readonly isLogged = computed(() => this.auth.isLoggedSignal());

  protected readonly isResolved = computed(() => {
    const t = this.topic();
    return !!t && t.acceptedAnswerId != null;
  });

  /** Auteur du topic == utilisateur courant (ownership via slug). */
  protected readonly isOwner = computed(() => {
    const t = this.topic();
    const slug = this.currentUserSlug();
    return !!t && slug !== null && slug === t.author?.slug;
  });

  // --- Gating des actions ---------------------------------------------------
  protected readonly canManage = computed(() => this.isOwner() || this.auth.isAdmin());
  protected readonly canPublish = computed(() => this.topic()?.status === 'draft' && this.isOwner());
  /** Pin/lock/masquage : MODÉRATEUR+ (réservé à la modération). */
  protected readonly canModerate = computed(() => this.auth.isModeratorSignal());

  /** Le contenu réel masqué reste visible pour le staff (le back l'envoie). */
  protected readonly isStaff = computed(() => this.auth.isModeratorSignal());
  protected readonly isHidden = computed(() => !!this.topic()?.isHidden);

  /** Sujet « chaud » (badge Hot). Masqué tant que le back ne projette pas `isHot`. */
  protected readonly isHot = computed(() => !!this.topic()?.isHot);

  /**
   * Actions Save/Report réservées aux non-modérateurs connectés.
   * (Le staff dispose déjà du panneau « Outils de modération ».)
   */
  protected readonly showMemberActions = computed(() => this.isLogged() && !this.canModerate());

  /**
   * État local optimiste du bookmark. `null` = endpoint indisponible (champ
   * `isSaved` absent du DTO) -> bouton « Save » masqué (UI dégradée proprement).
   */
  protected readonly saved = signal<boolean | null>(null);
  protected readonly savingBookmark = signal<boolean>(false);
  protected readonly canSave = computed(() => this.saved() !== null);

  // --- Modale de masquage ---------------------------------------------------
  protected readonly hideModalOpen = signal<boolean>(false);

  // --- Modale de signalement ------------------------------------------------
  protected readonly reportModalOpen = signal<boolean>(false);
  protected readonly reporting = signal<boolean>(false);

  async ngOnInit(): Promise<void> {
    const slug = this.route.snapshot.paramMap.get('slug') ?? '';
    this.slug.set(slug);
    await this.loadTopic(true, true);
  }

  /** Slug du lecteur connecté (propriété du sujet) ; remis à zéro hors session. */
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

  ngOnDestroy(): void {
    if (this.copyResetTimer) clearTimeout(this.copyResetTimer);
  }

  public async reloadTopic(): Promise<void> {
    await this.loadTopic(false);
  }

  /**
   * `initial` : premier chargement, éventuellement servi par le cache de transfert SSR.
   * Tout autre chargement (après une action, au changement de lecteur) le contourne.
   */
  private async loadTopic(showLoading = true, initial = false): Promise<void> {
    const token = ++this.loadToken;
    const { logged } = this.viewer.capture({ ssrSnapshot: initial });
    this.syncCurrentUser(logged);
    if (showLoading) {
      this.loading.set(true);
    }
    this.notFound.set(false);

    try {
      // Sans céder la main si la réponse vient du cache de transfert : le 1er rendu client
      // reprend alors le DOM serveur (cf. firstValueSync).
      const pending = firstValueSync(this.topicService.getBySlug(this.slug(), !initial));
      const topic = pending instanceof Promise ? await pending : pending;
      if (token !== this.loadToken) return;
      this.topic.set(topic);

      // SEO du contenu (canonical par langue, hreflang via le groupe de
      // traductions, OG/Twitter, JSON-LD DiscussionForumPosting).
      this.contentSeo.apply({
        kind: 'topic',
        basePath: 'forum',
        slug: topic.slug,
        language: topic.language,
        title: topic.title,
        description: topic.bodyMarkdown,
        body: topic.bodyMarkdown,
        image: firstMarkdownImage(topic.bodyMarkdown),
        translations: topic.translations,
        indexable: topic.status === 'published' && !topic.isHidden,
        authorName: topic.author?.username?.trim() || topic.author?.slug,
        authorSlug: topic.author?.slug,
        createdAt: topic.createdAt,
        updatedAt: topic.updatedAt,
        viewCount: topic.viewCount ?? null,
        breadcrumbSectionKey: 'nav.forum',
        breadcrumbSectionPath: 'forum',
      });

      this.score.set(topic.score ?? 0);
      this.myVote.set(topic.myVote ?? null);
      // `isSaved` absent (endpoint favori non livré) => bookmark indisponible (null).
      this.saved.set(topic.isSaved ?? null);
    } catch (error) {
      if (token !== this.loadToken) return;
      if (apiErrorStatus(error) === 404) {
        this.notFound.set(true);
        this.contentSeo.applyNotFound();
      } else {
        console.error(error);
        this.contentSeo.applyUnavailable();
        this.toaster.error(apiErrorMessage(error) ?? this.translate.instant('forum.topicDetail.loadError'));
      }
    } finally {
      if (token === this.loadToken) {
        this.loading.set(false);
        this.cdr.markForCheck();
      }
    }
  }

  protected displayName(author?: UserPreview | null): string {
    if (!author) return this.translate.instant('forum.topicDetail.unknownUser');
    return author.username?.trim() || author.slug;
  }

  /** Copie le code d'un extrait dans le presse-papiers (feedback `aria-live`). */
  protected async copySnippet(code: string, id: number, fileName?: string | null): Promise<void> {
    if (!navigator?.clipboard) {
      this.toaster.error(this.translate.instant('forum.topicDetail.copyUnsupported'));
      return;
    }

    try {
      await navigator.clipboard.writeText(code);
      this.copiedId.set(id);
      this.copyStatus.set(
        this.translate.instant('forum.topicDetail.copiedStatus', { name: fileName ?? '' })
          .replace(/\s+/g, ' ')
          .trim()
      );

      if (this.copyResetTimer) clearTimeout(this.copyResetTimer);
      this.copyResetTimer = setTimeout(() => {
        this.copiedId.set(null);
        this.copyStatus.set('');
        this.cdr.markForCheck();
      }, 2000);
    } catch (error) {
      console.error(error);
      this.toaster.error(this.translate.instant('forum.topicDetail.copyFailed'));
    } finally {
      this.cdr.markForCheck();
    }
  }

  // --- Vote -----------------------------------------------------------------

  /** Redirige l'utilisateur anonyme vers la connexion (retour sur la page courante). */
  protected goToLogin(): void {
    void this.router.navigate(['/', this.language.current(), 'login'], {
      queryParams: { redirect: this.router.url },
    });
  }

  /**
   * Vote optimiste avec rollback. La sémantique de bascule (même valeur =>
   * annule, opposée => inverse) est appliquée localement puis confirmée par le
   * back ; en cas d'erreur on restaure l'état précédent.
   */
  protected async vote(value: VoteValue): Promise<void> {
    const t = this.topic();
    if (!t) return;

    if (!this.isLogged()) {
      this.goToLogin();
      return;
    }
    if (this.voting()) return;

    const prevVote = this.myVote();
    const prevScore = this.score();

    const nextVote: VoteValue | null = prevVote === value ? null : value;
    // Delta = retrait de l'ancien vote + application du nouveau.
    const nextScore = prevScore - (prevVote ?? 0) + (nextVote ?? 0);

    this.myVote.set(nextVote);
    this.score.set(nextScore);
    this.voting.set(true);

    try {
      const result = await firstValueFrom(this.topicService.vote(t.id, value));
      const state = result.data;
      if (state) {
        this.score.set(state.score);
        this.myVote.set(state.myVote);
      }
    } catch (error) {
      this.myVote.set(prevVote);
      this.score.set(prevScore);
      console.error(error);
      this.toaster.error(apiErrorMessage(error) ?? this.translate.instant('forum.topicDetail.errorGeneric'));
    } finally {
      this.voting.set(false);
      this.cdr.markForCheck();
    }
  }

  // --- Bookmark (favori) ----------------------------------------------------

  /**
   * Bascule le bookmark (optimiste + rollback). No-op si l'endpoint favori n'est
   * pas encore disponible (`saved() === null`), auquel cas le bouton est masqué.
   */
  protected async toggleSave(): Promise<void> {
    const t = this.topic();
    const current = this.saved();
    if (!t || current === null) return;

    if (!this.isLogged()) {
      this.goToLogin();
      return;
    }
    if (this.savingBookmark()) return;

    const next = !current;
    this.saved.set(next);
    this.savingBookmark.set(true);

    try {
      const result = await firstValueFrom(this.topicService.toggleSave(t.id, next));
      const confirmed = result.data?.isSaved;
      if (typeof confirmed === 'boolean') this.saved.set(confirmed);
      this.toaster.success(
        this.translate.instant(next ? 'forum.topicDetail.saved' : 'forum.topicDetail.unsaved'),
      );
    } catch (error) {
      this.saved.set(current);
      console.error(error);
      this.toaster.error(apiErrorMessage(error) ?? this.translate.instant('forum.topicDetail.errorGeneric'));
    } finally {
      this.savingBookmark.set(false);
      this.cdr.markForCheck();
    }
  }

  // --- Signalement ----------------------------------------------------------

  protected openReport(): void {
    if (!this.isLogged()) {
      this.goToLogin();
      return;
    }
    this.reportModalOpen.set(true);
  }

  protected cancelReport(): void {
    this.reportModalOpen.set(false);
  }

  protected async confirmReport(reason: string): Promise<void> {
    const t = this.topic();
    if (!t) return;
    this.reporting.set(true);
    try {
      await firstValueFrom(this.topicService.report(t.id, reason));
      this.toaster.success(this.translate.instant('forum.topicDetail.reportSuccess'));
      this.reportModalOpen.set(false);
    } catch (error) {
      console.error(error);
      this.toaster.error(apiErrorMessage(error) ?? this.translate.instant('forum.topicDetail.reportError'));
    } finally {
      this.reporting.set(false);
      this.cdr.markForCheck();
    }
  }

  // --- Actions --------------------------------------------------------------

  protected async publish(): Promise<void> {
    const t = this.topic();
    if (!t) return;
    await this.run(
      () => this.topicService.publish(t.id),
      this.translate.instant('forum.topicDetail.published'),
      () => this.loadTopic(false)
    );
  }

  protected async remove(): Promise<void> {
    const t = this.topic();
    if (!t) return;
    await this.run(
      () => this.topicService.delete(t.id),
      this.translate.instant('forum.topicDetail.deleted'),
      async () => {
        await this.router.navigate(['/', this.language.current(), 'forum']);
      }
    );
  }

  protected async togglePin(): Promise<void> {
    const t = this.topic();
    if (!t) return;
    await this.run(
      () => this.topicService.pin(t.id, !t.isPinned),
      t.isPinned
        ? this.translate.instant('forum.topicDetail.unpinned')
        : this.translate.instant('forum.topicDetail.pinnedSuccess'),
      () => this.loadTopic(false)
    );
  }

  protected async toggleLock(): Promise<void> {
    const t = this.topic();
    if (!t) return;
    await this.run(
      () => this.topicService.lock(t.id, !t.isLocked),
      t.isLocked
        ? this.translate.instant('forum.topicDetail.unlocked')
        : this.translate.instant('forum.topicDetail.lockedSuccess'),
      () => this.loadTopic(false)
    );
  }

  // --- Masquage modération --------------------------------------------------

  /** Bouton « Masquer »/« Réafficher » selon `isHidden`. */
  protected toggleHide(): void {
    const t = this.topic();
    if (!t) return;
    if (t.isHidden) {
      void this.unhide();
    } else {
      this.hideModalOpen.set(true);
    }
  }

  protected cancelHide(): void {
    this.hideModalOpen.set(false);
  }

  protected async confirmHide(reason: string): Promise<void> {
    const t = this.topic();
    if (!t) return;
    await this.run(
      () => this.moderation.hideTopic(t.id, reason),
      this.translate.instant('moderation.topicHidden'),
      () => this.loadTopic(false)
    );
    this.hideModalOpen.set(false);
  }

  private async unhide(): Promise<void> {
    const t = this.topic();
    if (!t) return;
    await this.run(
      () => this.moderation.unhideTopic(t.id),
      this.translate.instant('moderation.topicUnhidden'),
      () => this.loadTopic(false)
    );
  }

  private async run(
    action: () => ReturnType<TopicService['publish']>,
    successMessage: string,
    onSuccess: () => void | Promise<void>
  ): Promise<void> {
    this.mutating.set(true);
    try {
      await firstValueFrom(action());
      this.toaster.success(successMessage);
      await onSuccess();
    } catch (error) {
      console.error(error);
      this.toaster.error(apiErrorMessage(error) ?? this.translate.instant('forum.topicDetail.errorGeneric'));
    } finally {
      this.mutating.set(false);
      this.cdr.markForCheck();
    }
  }
}
