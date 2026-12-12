import {
  ChangeDetectionStrategy,
  ChangeDetectorRef,
  Component,
  OnInit,
  computed,
  effect,
  inject,
  signal,
  untracked,
} from '@angular/core';
import { DatePipe } from '@angular/common';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { TranslateModule, TranslateService } from '@ngx-translate/core';

import { ModuleService } from '../../../services/request/tutorial/module.service';
import { ProgressService } from '../../../services/request/tutorial/progress.service';
import { AuthService } from '../../../services/request/auth.service';
import { ToastService } from '../../../services/toaster/toast.service';
import { ContentSeoService } from '../../../services/meta/content-seo.service';
import { LanguageService } from '../../../services/core/language';
import { localizeCommands } from '../../../pipes/loc-link.pipe';
import { firstValueSync } from '../../../services/utils/first-value-sync';
import {
  LessonListItem,
  ModuleDetail,
  UserPreview,
} from '../../../models/tutorial/tutorial.model';
import {
  LessonGateState,
  ProgressMap,
  lessonGateState,
  publishedSequence,
  resumeLesson,
  unlockedLessonIds,
} from '../../../services/utils/lesson-gating';

import { PageHeadComponent } from '../../shared/page-head/page-head';
import { EmptyStateComponent } from '../../shared/empty-state/empty-state';
import { ErrorStateComponent } from '../../shared/error-state/error-state';
import { SkeletonLinesComponent } from '../../shared/skeleton/skeleton-lines';
import { SkeletonCardComponent } from '../../shared/skeleton/skeleton-card';
import { SunRatingComponent } from '../../shared/sun-rating/sun-rating';
import { ProgBarComponent } from '../../shared/prog-bar/prog-bar';
import { RoleBadgeComponent } from '../../shared/role-badge/role-badge.component';
import { FusionSepComponent } from '../../shared/fusion-sep/fusion-sep';
import { AuthorLinkComponent } from '../../shared/author-link/author-link';
import { PvzfSpriteComponent } from '../../shared/pvzf-sprite/pvzf-sprite';
import { LocLinkPipe } from '../../../pipes/loc-link.pipe';
import { apiErrorMessage, apiErrorStatus } from '../../../core/api-error';

/** Compteurs derives de progression d'un module. */
interface ModuleStats {
  done: number;
  total: number;
  pct: number;
  minutes: number;
  difficulty: number;
  complete: boolean;
}

/**
 * Page de detail d'un module (lecture seule) : apercu d'un module et de ses
 * mini-cours, avec progression, gating done/locked/current et reprise locale.
 * Reutilise `ModuleService.getBySlug` (aucun nouvel endpoint) et la logique de
 * gating factorisee dans `lesson-gating`.
 *
 * Signal-first / OnPush / zoneless : aucun champ plat mute en async.
 */
@Component({
  selector: 'app-tutorial-module-detail',
  standalone: true,
  imports: [
    RouterLink,
    DatePipe,
    TranslateModule,
    PageHeadComponent,
    EmptyStateComponent,
    ErrorStateComponent,
    SkeletonLinesComponent,
    SkeletonCardComponent,
    SunRatingComponent,
    ProgBarComponent,
    RoleBadgeComponent,
    FusionSepComponent,
    AuthorLinkComponent,
    PvzfSpriteComponent,
    LocLinkPipe,
  ],
  templateUrl: './module-detail.html',
  styleUrl: './module-detail.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ModuleDetailComponent implements OnInit {

  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly moduleService = inject(ModuleService);
  private readonly progressService = inject(ProgressService);
  protected readonly auth = inject(AuthService);
  private readonly toaster = inject(ToastService);
  private readonly cdr = inject(ChangeDetectorRef);
  private readonly translate = inject(TranslateService);
  private readonly contentSeo = inject(ContentSeoService);
  private readonly language = inject(LanguageService);

  protected readonly module = signal<ModuleDetail | null>(null);
  protected readonly loading = signal<boolean>(true);
  protected readonly hasError = signal<boolean>(false);
  protected readonly notFound = signal<boolean>(false);

  /** Duplication en cours (anti double-clic du bouton « Dupliquer »). */
  protected readonly duplicating = signal<boolean>(false);

  /** Slug courant : recharge le module et sa progression a chaque changement. */
  private readonly slug = signal<string>('');

  /** Le dernier chargement demandait-il les brouillons ? null tant que rien n'est charge. */
  private readonly loadedWithDrafts = signal<boolean | null>(null);

  /** Sidebar (sommaire + langues) repliable sur mobile (<1024px). */
  protected readonly sideOpen = signal<boolean>(false);

  protected readonly isModdeur = computed(() => this.auth.isModdeurSignal());
  protected readonly isLogged = computed(() => this.auth.isLoggedSignal());

  /** Module sans aucun mini-cours publie : etat « vide » dedie. */
  protected readonly isEmpty = computed(() => {
    const m = this.module();
    return !this.loading() && !this.hasError() && m != null && this.sequence().length === 0;
  });

  /** Carte de progression reactive (cache ProgressService). */
  private readonly progressMap = computed<ProgressMap>(() => this.progressService.progress());

  /** Mini-cours publies du module, dans l'ordre (base du gating et des compteurs). */
  protected readonly sequence = computed<LessonListItem[]>(() => {
    const m = this.module();
    return m ? publishedSequence(m.lessons) : [];
  });

  /**
   * Mini-cours non publies du module, hors parcours gate. L'API ne les renvoie qu'a leur
   * auteur et aux ADMIN+ : chacun reste donc ouvrable et editable depuis la page.
   */
  protected readonly drafts = computed<LessonListItem[]>(() =>
    (this.module()?.lessons ?? []).filter((l) => l.status !== 'published'),
  );

  /** Ids deverrouilles selon la progression (gating identique au curriculum). */
  private readonly unlockedIds = computed(() =>
    unlockedLessonIds(this.sequence(), this.progressMap()),
  );

  /** Premier mini-cours non termine (= reprise), null si tout est fait. */
  protected readonly resume = computed<LessonListItem | null>(() =>
    resumeLesson(this.sequence(), this.progressMap()),
  );

  private readonly currentId = computed<number | null>(() => this.resume()?.id ?? null);

  /** Compteurs agreges : % fait, minutes totales, difficulte max (1..3). */
  protected readonly stats = computed<ModuleStats>(() => {
    const seq = this.sequence();
    const map = this.progressMap();
    const total = seq.length;
    const done = seq.filter((l) => map.get(l.id) === 'done').length;
    const minutes = seq.reduce((sum, l) => sum + (l.readingMinutes ?? 0), 0);
    const difficulty = seq.reduce((max, l) => Math.max(max, this.difficultyOf(l) ?? 0), 0);
    return {
      done,
      total,
      pct: total === 0 ? 0 : Math.round((done / total) * 100),
      minutes,
      difficulty,
      complete: total > 0 && done === total,
    };
  });

  /** Echelle [1,2,3] pour les soleils de difficulte en template. */
  protected readonly difficultyScale = [1, 2, 3] as const;

  constructor() {
    // La session est restauree apres l'hydratation (AuthService.ensureSession) : sur un
    // chargement direct, la premiere requete part sans brouillons et reprend la reponse SSR
    // anonyme du transfer cache. Des que le role MODDER+ est confirme, on recharge une fois
    // pour exposer les brouillons visibles de l'appelant (auteur ou ADMIN+).
    effect(() => {
      if (this.isModdeur() && !this.loading() && this.loadedWithDrafts() === false) {
        untracked(() => void this.load());
      }
    });
  }

  ngOnInit(): void {
    // Recharge sur changement de slug (navigation entre modules sans demontage).
    this.route.paramMap.subscribe((params) => {
      this.slug.set(params.get('slug') ?? '');
      void this.load();
    });
  }

  protected async load(): Promise<void> {
    const slug = this.slug();
    this.loading.set(true);
    this.hasError.set(false);
    this.notFound.set(false);

    const includeDrafts = this.isModdeur();
    this.loadedWithDrafts.set(includeDrafts);

    try {
      // includeDrafts n'elargit qu'aux brouillons visibles de l'appelant (auteur ou ADMIN+).
      // Reponse du cache de transfert appliquee sans ceder la main : le 1er rendu client
      // reprend le DOM serveur au lieu de repasser par le squelette (cf. firstValueSync).
      const pending = firstValueSync(this.moduleService.getBySlug(slug, includeDrafts));
      const module = pending instanceof Promise ? await pending : pending;
      this.module.set(module);

      // SEO du contenu (canonical par langue, OG/Twitter, JSON-LD inLanguage)
      // — rendu côté serveur via MetaService. Module mono-langue : pas d'alternates.
      this.contentSeo.apply({
        kind: 'module',
        basePath: 'tutorial/module',
        slug: module.slug,
        language: module.language,
        title: module.title,
        description: module.summary,
        indexable: module.status === 'published',
        authorName: module.author?.username?.trim() || module.author?.slug,
        authorSlug: module.author?.slug,
        createdAt: module.createdAt,
        updatedAt: module.updatedAt,
        breadcrumbSectionKey: 'nav.tutorial',
        breadcrumbSectionPath: 'tutorial',
        lessons: module.lessons
          .filter((l) => l.status === 'published')
          .map((l) => ({ slug: l.slug, title: l.title, language: l.language })),
      });

      // Progression du module pour refleter les etats (connectes uniquement). Le contenu
      // s'affiche sans l'attendre : le rendu serveur, anonyme, n'en porte aucune trace.
      if (this.isLogged()) {
        this.loading.set(false);
        await firstValueFrom(this.progressService.getProgress(module.slug));
      } else {
        this.progressService.reset();
      }
    } catch (error) {
      if (apiErrorStatus(error) === 404) {
        this.notFound.set(true);
        this.contentSeo.applyNotFound();
      } else {
        console.error(error);
        this.hasError.set(true);
        this.contentSeo.applyUnavailable();
        this.toaster.error(apiErrorMessage(error) ?? this.translate.instant('tutorial.module.errorLoad'));
      }
    } finally {
      this.loading.set(false);
      this.cdr.markForCheck();
    }
  }

  /**
   * Duplique le module courant (MODDER+) puis redirige vers l'édition de la copie.
   * Le back crée une copie Draft (même langue, leçons/blocs/médias inclus).
   */
  protected async duplicate(): Promise<void> {
    const m = this.module();
    if (!m || !this.isModdeur() || this.duplicating()) return;

    this.duplicating.set(true);
    try {
      const res = await firstValueFrom(this.moduleService.duplicateModule(m.id));
      const slug = res.data;
      if (!slug) {
        this.toaster.error(res.message || this.translate.instant('tutorial.module.duplicateError'));
        return;
      }
      this.toaster.success(this.translate.instant('tutorial.module.duplicateSuccess'));
      await this.router.navigate(
        localizeCommands(['/tutorial/module', slug, 'edit'], this.language.current()) as unknown[],
      );
    } catch (error) {
      console.error(error);
      this.toaster.error(apiErrorMessage(error) ?? this.translate.instant('tutorial.module.duplicateError'));
    } finally {
      this.duplicating.set(false);
      this.cdr.markForCheck();
    }
  }

  /** Etat d'affichage d'un mini-cours (done / current / locked / available). */
  protected stateOf(lesson: LessonListItem): LessonGateState {
    return lessonGateState(lesson, this.progressMap(), this.unlockedIds(), this.currentId());
  }

  /** Difficulte normalisee 1..3 d'un mini-cours ; null si non renseignee. */
  protected difficultyOf(lesson: LessonListItem): number | null {
    const d = lesson.difficulty;
    return d == null ? null : Math.min(3, Math.max(1, d));
  }

  protected authorName(author?: UserPreview | null): string {
    if (!author) return this.translate.instant('tutorial.module.unknownAuthor');
    return author.username?.trim() || author.slug;
  }

  protected trackBySlug(_index: number, item: LessonListItem): string {
    return item.slug;
  }

  protected toggleSide(): void {
    this.sideOpen.update((v) => !v);
  }
}
