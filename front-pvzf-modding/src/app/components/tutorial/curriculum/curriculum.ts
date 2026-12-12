import {
  ChangeDetectionStrategy,
  ChangeDetectorRef,
  Component,
  OnInit,
  computed,
  inject,
  signal,
} from '@angular/core';
import { RouterLink } from '@angular/router';
import {
  CdkDragDrop,
  DragDropModule,
  moveItemInArray,
} from '@angular/cdk/drag-drop';
import { firstValueFrom, forkJoin } from 'rxjs';
import { TranslateModule, TranslateService } from '@ngx-translate/core';

import { ModuleService } from '../../../services/request/tutorial/module.service';
import { LessonService } from '../../../services/request/tutorial/lesson.service';
import { ProgressService } from '../../../services/request/tutorial/progress.service';
import { AuthService } from '../../../services/request/auth.service';
import { reloadOnViewerChange } from '../../../services/request/viewer-reload';
import { ToastService } from '../../../services/toaster/toast.service';
import { LanguageService } from '../../../services/core/language';
import { FilterPrefsService } from '../../../services/core/filter-prefs.service';
import { MetaService } from '../../../services/meta/meta.service';
import { ResponseStatusService } from '../../../services/meta/response-status.service';
import { buildSiteUrl, siteConfig } from '../../../site.config';
import {
  LessonListItem,
  ModuleDetail,
} from '../../../models/tutorial/tutorial.model';
import {
  LanguageDto,
  NATIVE_NAMES,
  SUPPORTED_LANGUAGES,
} from '../../../models/i18n/i18n.model';
import { CheckboxComponent } from '../../shared/checkbox/checkbox.component';
import { SelectComponent } from '../../shared/select/select.component';
import { SelectOption } from '../../shared/select/select.model';
import { languageOptions } from '../../shared/select/select-options';
import { PageHeadComponent } from '../../shared/page-head/page-head';
import { EmptyStateComponent } from '../../shared/empty-state/empty-state';
import { ProgBarComponent } from '../../shared/prog-bar/prog-bar';
import { SunRatingComponent } from '../../shared/sun-rating/sun-rating';
import { SkeletonLinesComponent } from '../../shared/skeleton/skeleton-lines';
import { SkeletonCardComponent } from '../../shared/skeleton/skeleton-card';
import { PvzfSpriteComponent } from '../../shared/pvzf-sprite/pvzf-sprite';
import { LocLinkPipe } from '../../../pipes/loc-link.pipe';
import { apiErrorMessage } from '../../../core/api-error';
import { firstValueSync } from '../../../services/utils/first-value-sync';

/** Stade Argent->Or (tiers de progression : Setup / Build / Ship). */
type StepStage = { key: 'setup' | 'build' | 'ship'; reached: boolean };

/** Vue dérivée d'un module avec ses compteurs de progression. */
interface ModuleProgress {
  done: number;
  total: number;
  complete: boolean;
}

/**
 * État d'affichage d'une ligne de mini-cours. `draft` : mini-cours non publié, hors du
 * parcours gaté — l'API ne le renvoie qu'à son auteur et aux ADMIN+, il reste donc
 * toujours cliquable (lecture + édition) au lieu d'être pris pour une étape verrouillée.
 */
type LessonState = 'draft' | 'done' | 'current' | 'locked' | 'available';

/**
 * Préférences persistées du cursus (`pvzf.filters.tutorial`).
 * Forme plate et extensible (cf. forum) pour ajout futur sans refonte.
 */
interface TutorialFilterPrefs {
  /** Langue de filtrage du contenu : code BCP-47 ou ALL_LANGUAGES. */
  lang: string;
  /** Taille de page (réservé : le cursus charge tout le sommaire pour l'instant). */
  perPage: number;
  /** Prévisualisation des brouillons (effective MODDER+ uniquement). */
  includeDrafts: boolean;
}

@Component({
  selector: 'app-tutorial-curriculum',
  standalone: true,
  imports: [
    RouterLink,
    DragDropModule,
    TranslateModule,
    CheckboxComponent,
    PageHeadComponent,
    EmptyStateComponent,
    ProgBarComponent,
    SunRatingComponent,
    SkeletonLinesComponent,
    SkeletonCardComponent,
    PvzfSpriteComponent,
    LocLinkPipe,
    SelectComponent,
  ],
  templateUrl: './curriculum.html',
  styleUrl: './curriculum.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class CurriculumComponent implements OnInit {

  /** Sentinelle « toutes langues » du sélecteur de langue de contenu (cf. forum). */
  protected static readonly ALL_LANGUAGES = 'all';

  private readonly moduleService = inject(ModuleService);
  private readonly lessonService = inject(LessonService);
  private readonly progressService = inject(ProgressService);
  private readonly responseStatus = inject(ResponseStatusService);
  protected readonly auth = inject(AuthService);
  private readonly toaster = inject(ToastService);
  private readonly cdr = inject(ChangeDetectorRef);
  private readonly translate = inject(TranslateService);
  private readonly languageService = inject(LanguageService);
  private readonly filterPrefs = inject(FilterPrefsService);
  private readonly metaService = inject(MetaService);

  /** Scope de persistance des filtres (`pvzf.filters.tutorial`). */
  private static readonly PREFS_SCOPE = 'tutorial';

  /** Langues proposées au filtre (backend si dispo, sinon repli statique). */
  protected readonly languageOptions = computed<LanguageDto[]>(() => {
    const fromApi = this.languageService.languages();
    if (fromApi.length > 0) return fromApi;
    return SUPPORTED_LANGUAGES.map((code) => ({
      code,
      nativeName: NATIVE_NAMES[code] ?? code,
      englishName: code,
    }));
  });

  /** Options du filtre langue : « toutes » puis noms natifs. */
  protected readonly languageSelectOptions = computed<SelectOption<string>[]>(() => [
    { value: CurriculumComponent.ALL_LANGUAGES, labelKey: 'tutorial.curriculum.allLanguages' },
    ...languageOptions(this.languageOptions()),
  ]);

  /** Mode réorganisation (drag-and-drop) — MODDER+ uniquement. */
  protected readonly reorderMode = signal<boolean>(false);

  /** Sommaire complet : modules du cursus avec leurs mini-cours. */
  protected readonly modules = signal<ModuleDetail[]>([]);
  protected readonly loading = signal<boolean>(true);
  protected readonly hasError = signal<boolean>(false);

  /**
   * Filtre par langue du contenu : code BCP-47 ou ALL_LANGUAGES.
   * Restauré depuis `pvzf.filters.tutorial` dans ngOnInit ; défaut = langue
   * détectée à la 1re visite. Découplé de la langue d'interface.
   */
  protected readonly languageFilter = signal<string>(CurriculumComponent.ALL_LANGUAGES);
  /**
   * Préférence « prévisualiser les brouillons », appliquée seulement pour un MODDER+ (cf. load) :
   * conservée telle quelle tant que le rôle n'est pas connu (session restaurée après l'hydratation).
   */
  protected readonly includeDrafts = signal<boolean>(false);

  /** Sommaire latéral repliable (<1024px). */
  protected readonly tocOpen = signal<boolean>(false);

  protected readonly isModdeur = computed(() => this.auth.isModdeurSignal());
  protected readonly isLogged = computed(() => this.auth.isLoggedSignal());
  protected readonly isEmpty = computed(() => !this.loading() && this.modules().length === 0);

  /** Réactif sur le cache de progression. */
  private readonly progressMap = computed(() => this.progressService.progress());

  /**
   * Séquence linéarisée des mini-cours publiés, dans l'ordre du cursus
   * (modules par ordre, puis mini-cours dans le module). Base du gating et
   * des compteurs de progression. La règle de verrouillage est :
   * « within-module-then-module-order » — un mini-cours est verrouillé si le
   * mini-cours immédiatement précédent dans CETTE séquence n'est pas `done`.
   * Le tout premier est toujours déverrouillé.
   */
  private readonly sequence = computed<LessonListItem[]>(() =>
    this.modules().flatMap((m) => m.lessons.filter((l) => l.status === 'published')),
  );

  protected readonly totalPublished = computed(() => this.sequence().length);

  protected readonly doneCount = computed(() => {
    const map = this.progressMap();
    return this.sequence().filter((l) => map.get(l.id) === 'done').length;
  });

  protected readonly percentDone = computed(() => {
    const total = this.totalPublished();
    return total === 0 ? 0 : Math.round((this.doneCount() / total) * 100);
  });

  protected readonly allComplete = computed(
    () => this.totalPublished() > 0 && this.doneCount() === this.totalPublished(),
  );

  /** Stepper Setup -> Build -> Ship mappé sur les tiers de progression. */
  protected readonly stages = computed<StepStage[]>(() => {
    const pct = this.percentDone();
    return [
      { key: 'setup', reached: pct > 0 || this.allComplete() },
      { key: 'build', reached: pct >= 34 },
      { key: 'ship', reached: pct >= 67 },
    ];
  });

  /** Premier mini-cours non terminé dans l'ordre du cursus (= reprise). */
  protected readonly resumeLesson = computed<LessonListItem | null>(() => {
    const map = this.progressMap();
    return this.sequence().find((l) => map.get(l.id) !== 'done') ?? null;
  });

  /**
   * Méta enrichie du mini-cours de reprise pour la carte « Resume » :
   * position cursus (module i / leçon j, base 1), durée et difficulté.
   */
  protected readonly resumeMeta = computed<{
    moduleIndex: number;
    lessonIndex: number;
    readingMinutes: number | null;
    difficulty: number | null;
  } | null>(() => {
    const target = this.resumeLesson();
    if (!target) return null;
    const mods = this.modules();
    for (let mi = 0; mi < mods.length; mi++) {
      const li = mods[mi].lessons.findIndex((l) => l.id === target.id);
      if (li !== -1) {
        return {
          moduleIndex: mi + 1,
          lessonIndex: li + 1,
          readingMinutes: target.readingMinutes ?? null,
          difficulty: this.difficultyOf(target),
        };
      }
    }
    return null;
  });

  /** Index du mini-cours « courant » (reprise) dans la séquence, pour le surlignage. */
  private readonly currentId = computed<number | null>(() => this.resumeLesson()?.id ?? null);

  /** Set des ids déverrouillés (premier + tous ceux suivant un `done`). */
  private readonly unlockedIds = computed<ReadonlySet<number>>(() => {
    const seq = this.sequence();
    const map = this.progressMap();
    const unlocked = new Set<number>();
    let prevDone = true; // le premier est toujours déverrouillé
    for (const lesson of seq) {
      if (prevDone) unlocked.add(lesson.id);
      prevDone = map.get(lesson.id) === 'done';
    }
    return unlocked;
  });

  /**
   * Jeton de la dernière requête de cursus. Les chargements concurrents (changement
   * de langue + bascule brouillons enchaînés) sont fréquents ; sans garde, la réponse
   * la plus lente écrase la plus récente. Seul le jeton courant applique son résultat.
   */
  private loadToken = 0;

  /**
   * Recharge quand le lecteur change (session restaurée après l'hydratation, connexion...) :
   * brouillons visibles et progression dépendent de lui.
   */
  private readonly viewer = reloadOnViewerChange(() => this.load(true));

  async ngOnInit(): Promise<void> {
    this.restorePrefs();
    await this.load();
  }

  /**
   * Restaure la langue de filtrage depuis `pvzf.filters.tutorial`.
   * Défaut = langue détectée à la 1re visite (figée), découplée de l'interface :
   * changer la langue d'UI n'altère plus ce filtre.
   */
  private restorePrefs(): void {
    const prefs = this.filterPrefs.get<TutorialFilterPrefs>(CurriculumComponent.PREFS_SCOPE, {
      lang: this.languageService.detectedLang() || CurriculumComponent.ALL_LANGUAGES,
      perPage: 12,
      includeDrafts: false,
    });
    this.languageFilter.set(prefs.lang);
    this.includeDrafts.set(prefs.includeDrafts);
  }

  /** `background` : rechargement du cursus affiché, sans repasser par le squelette. */
  protected async load(background = false): Promise<void> {
    const token = ++this.loadToken;
    const { logged, moddeur } = this.viewer.capture();
    if (!background) this.loading.set(true);
    this.hasError.set(false);

    const drafts = this.includeDrafts() && moddeur;
    const allLanguages = this.languageFilter() === CurriculumComponent.ALL_LANGUAGES;

    try {
      // Réponses du cache de transfert appliquées sans céder la main : le 1er rendu client
      // reprend le cursus rendu par le serveur au lieu du squelette (cf. firstValueSync).
      const pendingList = firstValueSync(
        this.moduleService.listCurriculum({
          language: allLanguages ? undefined : this.languageFilter(),
          allLanguages: allLanguages || undefined,
          includeDrafts: drafts || undefined,
        }),
      );
      const list = pendingList instanceof Promise ? await pendingList : pendingList;

      // Détail de chaque module (mini-cours ordonnés) en parallèle pour le sommaire.
      const pendingDetails = list.length
        ? firstValueSync(forkJoin(list.map((m) => this.moduleService.getBySlug(m.slug, drafts))))
        : [];
      const details = pendingDetails instanceof Promise ? await pendingDetails : pendingDetails;

      // Une charge plus récente a démarré pendant l'attente : on abandonne ce résultat
      // pour ne pas écraser l'état le plus à jour.
      if (token !== this.loadToken) return;

      const resolved = details.filter((d): d is ModuleDetail => d != null);
      this.modules.set(resolved);

      // JSON-LD BreadcrumbList + ItemList mis a jour apres chaque chargement du cursus.
      this.updateJsonLd(resolved);

      // Progression chargée pour les connectés ; anonyme -> map vide (géré côté service).
      // Le cursus s'affiche sans attendre la progression : le rendu serveur, anonyme,
      // n'en porte aucune trace.
      if (logged) {
        this.loading.set(false);
        await firstValueFrom(this.progressService.getProgress());
      } else {
        this.progressService.reset();
      }
    } catch (error) {
      if (token !== this.loadToken) return;
      console.error(error);
      this.hasError.set(true);
      // Cursus non chargé au rendu serveur : 503 (à retenter) plutôt qu'un hub vide indexé.
      if (this.modules().length === 0) this.responseStatus.unavailable();
      this.toaster.error(apiErrorMessage(error) ?? this.translate.instant('tutorial.curriculum.errorLoad'));
    } finally {
      if (token === this.loadToken) {
        this.loading.set(false);
        this.cdr.markForCheck();
      }
    }
  }

  // --- Progression (dérivés par module / par leçon) ---

  protected moduleProgress(module: ModuleDetail): ModuleProgress {
    const map = this.progressMap();
    const published = module.lessons.filter((l) => l.status === 'published');
    const done = published.filter((l) => map.get(l.id) === 'done').length;
    return { done, total: published.length, complete: published.length > 0 && done === published.length };
  }

  protected lessonState(lesson: LessonListItem): LessonState {
    if (lesson.status !== 'published') return 'draft';
    if (this.progressMap().get(lesson.id) === 'done') return 'done';
    if (!this.unlockedIds().has(lesson.id)) return 'locked';
    if (lesson.id === this.currentId()) return 'current';
    return 'available';
  }

  // --- Filtres / toolbar ---

  protected onLanguageChange(value: string): void {
    this.languageFilter.set(value);
    this.filterPrefs.patch<TutorialFilterPrefs>(CurriculumComponent.PREFS_SCOPE, { lang: value });
    void this.load();
  }

  protected async toggleDrafts(checked: boolean): Promise<void> {
    if (!this.isModdeur()) return;
    this.includeDrafts.set(checked);
    this.filterPrefs.patch<TutorialFilterPrefs>(CurriculumComponent.PREFS_SCOPE, { includeDrafts: checked });
    await this.load();
  }

  protected toggleReorder(): void {
    if (!this.isModdeur()) return;
    this.reorderMode.update((v) => !v);
  }

  protected toggleToc(): void {
    this.tocOpen.update((v) => !v);
  }

  // --- Réorganisation (drag-and-drop) ---

  /** Réordonne les modules du cursus puis persiste la nouvelle position. */
  protected async dropModule(event: CdkDragDrop<ModuleDetail[]>): Promise<void> {
    if (event.previousIndex === event.currentIndex) return;

    const reordered = [...this.modules()];
    moveItemInArray(reordered, event.previousIndex, event.currentIndex);
    this.modules.set(reordered);

    await this.persistOrder(
      () => this.moduleService.reorder(reordered.map((m) => m.id)),
      this.translate.instant('tutorial.curriculum.orderModulesSaved'),
    );
  }

  /** Réordonne les mini-cours d'un module puis persiste. */
  protected async dropLesson(event: CdkDragDrop<LessonListItem[]>, moduleId: number): Promise<void> {
    if (event.previousIndex === event.currentIndex) return;

    const modules = this.modules();
    const target = modules.find((m) => m.id === moduleId);
    if (!target) return;

    const lessons = [...target.lessons];
    moveItemInArray(lessons, event.previousIndex, event.currentIndex);
    this.modules.set(modules.map((m) => (m.id === moduleId ? { ...m, lessons } : m)));

    await this.persistOrder(
      () => this.lessonService.reorder(moduleId, lessons.map((l) => l.id)),
      this.translate.instant('tutorial.curriculum.orderLessonsSaved'),
    );
  }

  private async persistOrder(
    action: () => ReturnType<ModuleService['reorder']>,
    successMessage: string,
  ): Promise<void> {
    try {
      await firstValueFrom(action());
      this.toaster.success(successMessage);
    } catch (error) {
      console.error(error);
      this.toaster.error(apiErrorMessage(error) ?? this.translate.instant('tutorial.curriculum.errorReorder'));
      // L'état local diverge : on recharge la vérité serveur.
      await this.load();
    } finally {
      this.cdr.markForCheck();
    }
  }

  /** Emet les blocs JSON-LD BreadcrumbList + ItemList pour la page cursus. */
  private updateJsonLd(modules: ModuleDetail[]): void {
    const lang = this.languageService.current();
    const homeUrl = buildSiteUrl(`/${lang}`);
    const tutorialUrl = buildSiteUrl(`/${lang}/tutorial`);

    this.metaService.setJsonLd('curriculum-breadcrumb', {
      '@context': 'https://schema.org',
      '@type': 'BreadcrumbList',
      itemListElement: [
        {
          '@type': 'ListItem',
          position: 1,
          name: this.translate.instant('nav.home'),
          item: homeUrl,
        },
        {
          '@type': 'ListItem',
          position: 2,
          name: this.translate.instant('nav.tutorial'),
          item: tutorialUrl,
        },
      ],
    });

    if (modules.length > 0) {
      this.metaService.setJsonLd('curriculum-itemlist', {
        '@context': 'https://schema.org',
        '@type': 'ItemList',
        name: siteConfig.name + ' - ' + this.translate.instant('nav.tutorial'),
        itemListElement: modules
          .filter((m) => m.status === 'published')
          .map((m, index) => ({
            '@type': 'ListItem',
            position: index + 1,
            name: m.title,
            url: buildSiteUrl(`/${m.language}/tutorial/module/${m.slug}`),
          })),
      });
    } else {
      this.metaService.setJsonLd('curriculum-itemlist', null);
    }
  }

  protected trackBySlug(_index: number, item: { slug: string }): string {
    return item.slug;
  }

  /** Difficulte normalisee 1..3 d'un mini-cours ; null si non renseignee. */
  protected difficultyOf(lesson: LessonListItem): number | null {
    const d = lesson.difficulty;
    return d == null ? null : Math.min(3, Math.max(1, d));
  }
}
