import {
  ChangeDetectionStrategy,
  ChangeDetectorRef,
  Component,
  ElementRef,
  OnInit,
  PLATFORM_ID,
  computed,
  inject,
  signal,
  viewChild,
} from '@angular/core';
import { DatePipe, isPlatformBrowser } from '@angular/common';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { TranslateModule, TranslateService } from '@ngx-translate/core';

import { LessonService } from '../../../services/request/tutorial/lesson.service';
import { ProgressService } from '../../../services/request/tutorial/progress.service';
import { AuthService } from '../../../services/request/auth.service';
import { reloadOnViewerChange } from '../../../services/request/viewer-reload';
import { ToastService } from '../../../services/toaster/toast.service';
import { MarkdownService } from '../../../services/forum/markdown.service';
import { ContentBlock, LessonDetail, UserPreview } from '../../../models/tutorial/tutorial.model';
import { BlockRendererComponent } from '../../shared/block-renderer/block-renderer';
import { RoleBadgeComponent } from '../../shared/role-badge/role-badge.component';
import { AuthorLinkComponent } from '../../shared/author-link/author-link';
import { PvzfSpriteComponent } from '../../shared/pvzf-sprite/pvzf-sprite';
import { LocLinkPipe } from '../../../pipes/loc-link.pipe';
import { firstValueSync } from '../../../services/utils/first-value-sync';
import { LanguageService } from '../../../services/core/language';
import {
  absoluteImageUrl,
  ContentSeoService,
  firstMarkdownImage,
} from '../../../services/meta/content-seo.service';
import { ShareImage } from '../../../services/meta/meta.service';
import { apiErrorMessage, apiErrorStatus } from '../../../core/api-error';

interface TocEntry {
  id: string;
  text: string;
}

@Component({
  selector: 'app-tutorial-lesson-detail',
  standalone: true,
  imports: [RouterLink, DatePipe, TranslateModule, BlockRendererComponent, RoleBadgeComponent, AuthorLinkComponent, PvzfSpriteComponent, LocLinkPipe],
  templateUrl: './lesson-detail.html',
  styleUrl: './lesson-detail.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class LessonDetailComponent implements OnInit {

  protected readonly md = inject(MarkdownService);
  protected readonly auth = inject(AuthService);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly language = inject(LanguageService);
  private readonly lessonService = inject(LessonService);
  private readonly progressService = inject(ProgressService);
  private readonly toaster = inject(ToastService);
  private readonly cdr = inject(ChangeDetectorRef);
  private readonly translate = inject(TranslateService);
  private readonly contentSeo = inject(ContentSeoService);
  private readonly isBrowser = isPlatformBrowser(inject(PLATFORM_ID));

  private readonly bodyRef = viewChild('lessonBody', { read: ElementRef });

  protected readonly lesson = signal<LessonDetail | null>(null);
  protected readonly loading = signal<boolean>(true);
  protected readonly notFound = signal<boolean>(false);
  protected readonly mutating = signal<boolean>(false);
  protected readonly toc = signal<TocEntry[]>([]);

  /** Slug courant (paramètre de route). */
  private readonly slug = signal<string>('');

  /**
   * Recharge quand le lecteur change (session restaurée après l'hydratation, connexion...) :
   * brouillons visibles, précédent/suivant et progression dépendent de lui.
   */
  private readonly viewer = reloadOnViewerChange(() => this.load(this.slug()));

  /** Jeton du dernier chargement : une réponse plus ancienne (précédent/suivant enchaînés) n'écrase pas la plus récente. */
  private loadToken = 0;

  protected readonly isModdeur = computed(() => this.auth.isModdeurSignal());
  protected readonly isAdmin = computed(() => this.auth.isAdminSignal());
  protected readonly isLogged = computed(() => this.auth.isLoggedSignal());

  private readonly progressMap = computed(() => this.progressService.progress());

  protected readonly isDone = computed(() => {
    const l = this.lesson();
    return l ? this.progressMap().get(l.id) === 'done' : false;
  });

  /** Blocs ordonnés ; fallback back-compat sur `bodyMarkdown` si aucun bloc. */
  protected readonly blocks = computed<ContentBlock[]>(() => {
    const l = this.lesson();
    if (!l) return [];
    if (l.contentBlocks?.length) return l.contentBlocks;
    if (l.bodyMarkdown) {
      return [{ id: -1, order: 0, type: 'markdown', markdown: l.bodyMarkdown }];
    }
    return [];
  });

  protected readonly canPublish = computed(() => this.isModdeur() && this.lesson()?.status !== 'published');

  /** En cours de création/résolution du topic de discussion (anti double-clic). */
  protected readonly discussing = signal<boolean>(false);

  /** Difficulté normalisée 1..3 ; null si non renseignée (chip omis). */
  protected readonly difficulty = computed<number | null>(() => {
    const d = this.lesson()?.difficulty;
    return d == null ? null : Math.min(3, Math.max(1, d));
  });

  /** Échelle [1,2,3] pour itérer les soleils en template (plein/creux). */
  protected readonly difficultyScale = [1, 2, 3] as const;

  /** Nombre de modders discutant la leçon (0 si aucune discussion). */
  protected readonly modderCount = computed<number>(() => this.lesson()?.discussionModderCount ?? 0);

  async ngOnInit(): Promise<void> {
    // Recharge sur changement de slug (navigation précédent/suivant sans démontage).
    this.route.paramMap.subscribe((params) => {
      const slug = params.get('slug') ?? '';
      this.slug.set(slug);
      void this.load(slug);
    });
  }

  private async load(slug: string): Promise<void> {
    const token = ++this.loadToken;
    const { logged, moddeur } = this.viewer.capture();
    // Rechargement de la leçon affichée (changement de lecteur, publication) : contenu conservé.
    if (this.lesson()?.slug !== slug) {
      this.loading.set(true);
      this.toc.set([]);
    }
    this.notFound.set(false);

    try {
      // Le back n'autorise includeDrafts qu'aux MODDER+ ; sinon il est ignoré. Réponse du
      // cache de transfert appliquée sans céder la main : le 1er rendu client reprend le DOM
      // serveur au lieu de repasser par le squelette (cf. firstValueSync).
      const pending = firstValueSync(this.lessonService.getBySlug(slug, moddeur));
      const lesson = pending instanceof Promise ? await pending : pending;
      if (token !== this.loadToken) return;
      this.lesson.set(lesson);
      // Sommaire tiré des données, donc présent dès le rendu serveur : construit après coup
      // depuis le DOM, il s'insérait au-dessus de l'article en mobile (décalage de mise en page).
      this.toc.set(this.tocEntries(this.bodyHeadings()));

      // SEO du contenu (canonical par langue, OG/Twitter, JSON-LD TechArticle
      // inLanguage) — rendu côté serveur. Leçon mono-langue : pas d'alternates.
      this.contentSeo.apply({
        kind: 'lesson',
        basePath: 'tutorial/lecon',
        slug: lesson.slug,
        language: lesson.language,
        title: lesson.title,
        description: lesson.summary ?? this.firstMarkdown(lesson),
        indexable: lesson.status === 'published',
        image: this.shareImage(lesson),
        authorName: lesson.author?.username?.trim() || lesson.author?.slug,
        authorSlug: lesson.author?.slug,
        createdAt: lesson.createdAt,
        updatedAt: lesson.updatedAt,
        breadcrumbSectionKey: 'nav.tutorial',
        breadcrumbSectionPath: 'tutorial',
        readingMinutes: lesson.readingMinutes ?? null,
        difficulty: lesson.difficulty ?? null,
        moduleSlug: lesson.moduleSlug ?? null,
      });

      // Progression du module pour refléter l'état « terminé » (connectés uniquement). Le
      // contenu s'affiche sans l'attendre : le rendu serveur, anonyme, n'en porte aucune trace.
      if (logged) {
        this.loading.set(false);
        await firstValueFrom(this.progressService.getProgress(lesson.moduleSlug));
      }
    } catch (error) {
      if (token !== this.loadToken) return;
      if (apiErrorStatus(error) === 404) {
        this.notFound.set(true);
        this.contentSeo.applyNotFound();
      } else {
        console.error(error);
        this.contentSeo.applyUnavailable();
        this.toaster.error(apiErrorMessage(error) ?? this.translate.instant('tutorial.lesson.errorLoad'));
      }
    } finally {
      if (token === this.loadToken) {
        this.loading.set(false);
        this.cdr.markForCheck();
        // Construit le sommaire après le rendu du corps (h2 disponibles dans le DOM).
        // setTimeout(0) : macrotask exécutée une fois le block-renderer projeté.
        if (this.isBrowser) {
          setTimeout(() => this.buildToc(), 0);
        }
      }
    }
  }

  /** Image de partage : 1re image (bloc image/galerie, sinon image markdown) du mini-cours. */
  private shareImage(lesson: LessonDetail): ShareImage | null {
    for (const block of lesson.contentBlocks ?? []) {
      if (block.type === 'image' || block.type === 'gallery') {
        const image = block.images?.find((i) => absoluteImageUrl(i.url));
        if (image) return { url: absoluteImageUrl(image.url)!, alt: image.alt || image.caption || null };
      }
      if (block.type === 'markdown') {
        const image = firstMarkdownImage(block.markdown);
        if (image) return image;
      }
    }
    return firstMarkdownImage(lesson.bodyMarkdown);
  }

  /** Premier bloc markdown du mini-cours : repli de description meta si pas de résumé. */
  private firstMarkdown(lesson: LessonDetail): string | null {
    const block = lesson.contentBlocks?.find((b) => b.type === 'markdown' && b.markdown?.trim());
    return block?.markdown ?? lesson.bodyMarkdown ?? null;
  }

  /** Titres h2 que produira le rendu du corps (blocs Markdown et encadrés, dans l'ordre). */
  private bodyHeadings(): string[] {
    return [...this.blocks()]
      .sort((a, b) => a.order - b.order)
      .filter((block) => block.type === 'markdown' || (block.type === 'callout' && !!block.calloutVariant))
      .flatMap((block) => this.md.headingTexts(block.markdown));
  }

  /** Entrées du sommaire : id slugifié et unique par titre ; titres vides ignorés. */
  private tocEntries(texts: readonly string[]): TocEntry[] {
    const used = new Set<string>();
    const entries: TocEntry[] = [];

    for (const raw of texts) {
      const text = raw.trim();
      if (!text) continue;
      const id = this.slugify(text) || 'section';
      let unique = id;
      let n = 2;
      while (used.has(unique)) unique = `${id}-${n++}`;
      used.add(unique);
      entries.push({ id: unique, text });
    }

    return entries;
  }

  /**
   * Recale le sommaire sur les h2 réellement rendus et leur pose l'id d'ancre. Le DOM fait
   * foi : si le rendu diverge des données, le sommaire est remplacé.
   */
  private buildToc(): void {
    const host = this.bodyRef()?.nativeElement as HTMLElement | undefined;
    if (!host) {
      this.toc.set([]);
      return;
    }

    const headings = Array.from(host.querySelectorAll<HTMLHeadingElement>('h2')).filter((h) =>
      (h.textContent ?? '').trim(),
    );
    const entries = this.tocEntries(headings.map((h) => h.textContent ?? ''));

    headings.forEach((h, i) => {
      h.id = entries[i].id;
      h.setAttribute('tabindex', '-1');
    });

    const current = this.toc();
    const unchanged =
      current.length === entries.length &&
      current.every((entry, i) => entry.id === entries[i].id && entry.text === entries[i].text);
    if (!unchanged) {
      this.toc.set(entries);
      this.cdr.markForCheck();
    }
  }

  protected scrollTo(event: Event, id: string): void {
    event.preventDefault();
    if (!this.isBrowser) return;
    const target = document.getElementById(id);
    if (!target) return;

    const reduced = window.matchMedia('(prefers-reduced-motion: reduce)').matches;
    target.scrollIntoView({ behavior: reduced ? 'auto' : 'smooth', block: 'start' });
    target.focus({ preventScroll: true });
  }

  private slugify(text: string): string {
    return text
      .toLowerCase()
      .normalize('NFD')
      .replace(/[̀-ͯ]/g, '')
      .replace(/[^a-z0-9]+/g, '-')
      .replace(/^-+|-+$/g, '');
  }

  protected displayName(author?: UserPreview | null): string {
    if (!author) return this.translate.instant('tutorial.lesson.unknownAuthor');
    return author.username?.trim() || author.slug;
  }

  protected async markComplete(): Promise<void> {
    const l = this.lesson();
    if (!l || this.mutating()) return;

    this.mutating.set(true);
    try {
      await firstValueFrom(this.progressService.setProgress(l.id, 'done'));
      this.toaster.success(this.translate.instant('tutorial.progress.markedDone'));
    } catch (error) {
      console.error(error);
      this.toaster.error(apiErrorMessage(error) ?? this.translate.instant('tutorial.lesson.errorGeneric'));
    } finally {
      this.mutating.set(false);
      this.cdr.markForCheck();
    }
  }

  /**
   * Pont « discuter ce cours » : navigue vers le topic lié s'il existe déjà,
   * sinon crée la discussion côté back (POST) puis redirige vers /forum/{slug}.
   * Réservé aux connectés ; les anonymes voient un lien de connexion (template).
   */
  protected async discuss(): Promise<void> {
    const l = this.lesson();
    if (!l || this.discussing()) return;

    const lang = this.language.current();
    const existing = l.discussionTopicSlug?.trim();
    if (existing) {
      await this.router.navigate(['/', lang, 'forum', existing]);
      return;
    }

    this.discussing.set(true);
    try {
      const res = await firstValueFrom(this.lessonService.startDiscussion(l.id));
      await this.router.navigate(['/', lang, 'forum', res.slug]);
    } catch (error) {
      console.error(error);
      this.toaster.error(apiErrorMessage(error) ?? this.translate.instant('tutorial.lesson.errorGeneric'));
    } finally {
      this.discussing.set(false);
      this.cdr.markForCheck();
    }
  }

  protected async publish(): Promise<void> {
    const l = this.lesson();
    if (!l) return;
    await this.run(
      () => this.lessonService.update(l.id, { status: 'published' }),
      this.translate.instant('tutorial.lesson.published'),
      () => this.load(l.slug),
    );
  }

  protected async remove(): Promise<void> {
    const l = this.lesson();
    if (!l) return;
    await this.run(
      () => this.lessonService.delete(l.id),
      this.translate.instant('tutorial.lesson.deleted'),
      async () => {
        await this.router.navigate(['/', this.language.current(), 'tutorial']);
      },
    );
  }

  private async run(
    action: () => ReturnType<LessonService['update']>,
    successMessage: string,
    onSuccess: () => void | Promise<void>,
  ): Promise<void> {
    this.mutating.set(true);
    try {
      await firstValueFrom(action());
      this.toaster.success(successMessage);
      await onSuccess();
    } catch (error) {
      console.error(error);
      this.toaster.error(apiErrorMessage(error) ?? this.translate.instant('tutorial.lesson.errorGeneric'));
    } finally {
      this.mutating.set(false);
      this.cdr.markForCheck();
    }
  }
}
