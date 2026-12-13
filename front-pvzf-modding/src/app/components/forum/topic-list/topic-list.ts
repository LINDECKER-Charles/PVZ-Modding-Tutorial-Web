import {
  ChangeDetectionStrategy,
  ChangeDetectorRef,
  Component,
  DestroyRef,
  OnDestroy,
  OnInit,
  computed,
  inject,
  signal,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { firstValueFrom, skip } from 'rxjs';
import { ActivatedRoute, ParamMap, Router, RouterLink } from '@angular/router';
import { TranslateModule, TranslateService } from '@ngx-translate/core';

import { TopicCardComponent } from '../topic-card/topic-card';
import { PvzfSpriteComponent } from '../../shared/pvzf-sprite/pvzf-sprite';
import { CheckboxComponent } from '../../shared/checkbox/checkbox.component';
import { PageHeadComponent } from '../../shared/page-head/page-head';
import { EmptyStateComponent } from '../../shared/empty-state/empty-state';
import { SkeletonCardComponent } from '../../shared/skeleton/skeleton-card';
import { PaginationComponent } from '../../shared/pagination/pagination';
import { SelectComponent } from '../../shared/select/select.component';
import { SelectOption } from '../../shared/select/select.model';
import { languageOptions } from '../../shared/select/select-options';
import { TopicService } from '../../../services/request/forum/topic.service';
import { ForumCategoryService } from '../../../services/request/forum/forum-category.service';
import { AuthService } from '../../../services/request/auth.service';
import { LanguageService } from '../../../services/core/language';
import { FilterPrefsService } from '../../../services/core/filter-prefs.service';
import { ToastService } from '../../../services/toaster/toast.service';
import { MetaService } from '../../../services/meta/meta.service';
import { ResponseStatusService } from '../../../services/meta/response-status.service';
import { buildSiteUrl, NOINDEX_ROBOTS, siteConfig } from '../../../site.config';
import {
  CategoryDto,
  TopicListItem,
  TopicQuery,
  TopicSort,
  TopicType,
} from '../../../models/forum/forum.model';
import { LanguageDto, NATIVE_NAMES, SUPPORTED_LANGUAGES } from '../../../models/i18n/i18n.model';
import { LocLinkPipe } from '../../../pipes/loc-link.pipe';
import { categoryLabelKey } from '../../../pipes/category-label.pipe';
import { apiErrorMessage } from '../../../core/api-error';
import { firstValueSync } from '../../../services/utils/first-value-sync';

type TypeFilter = TopicType | undefined;
/** Valeur du filtre langue : un code BCP-47, ou 'all' pour « toutes les langues ». */
type LanguageFilter = string;
/**
 * Onglet actif de la liste forum, modélisé explicitement (PP-F1) plutôt qu'un
 * booléen ambigu : `'questions'` (publiées) vs `'drafts'` (brouillons de l'appelant).
 */
type ForumTab = 'questions' | 'drafts';

interface SortOption {
  value: TopicSort;
  labelKey: string;
}

/**
 * Préférences persistées du forum (`pvzf.filters.forum`).
 * Forme volontairement plate et extensible : PP-F1 ajoutera `status`
 * ('questions' | 'drafts') sans refonte du service de prefs.
 */
interface ForumFilterPrefs {
  /** Langue de filtrage du contenu : code BCP-47 ou ALL_LANGUAGES. */
  lang: LanguageFilter;
  /** Tri courant (segments/menu « plus »). */
  sort: TopicSort;
  /** Taille de page. */
  perPage: number;
  /** Onglet actif (PP-F1) : questions publiées vs brouillons de l'appelant. */
  status: ForumTab;
  /** Masquage des questions résolues (réponse acceptée). */
  hideResolved: boolean;
}

@Component({
  selector: 'app-topic-list',
  standalone: true,
  imports: [
    RouterLink,
    TranslateModule,
    TopicCardComponent,
    CheckboxComponent,
    LocLinkPipe,
    PageHeadComponent,
    EmptyStateComponent,
    SkeletonCardComponent,
    PaginationComponent,
    PvzfSpriteComponent,
    SelectComponent,
  ],
  templateUrl: './topic-list.html',
  styleUrl: './topic-list.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class TopicListComponent implements OnInit, OnDestroy {

  private readonly topicService = inject(TopicService);
  private readonly categoryService = inject(ForumCategoryService);
  private readonly auth = inject(AuthService);
  private readonly language = inject(LanguageService);
  private readonly filterPrefs = inject(FilterPrefsService);
  private readonly toaster = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly cdr = inject(ChangeDetectorRef);
  private readonly metaService = inject(MetaService);
  private readonly responseStatus = inject(ResponseStatusService);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly destroyRef = inject(DestroyRef);

  /** Paramètre d'URL de la page courante (`?page=N`, absent en page 1) : pagination crawlable. */
  public static readonly PAGE_PARAM = 'page';

  private static readonly SEARCH_DEBOUNCE_MS = 300;
  /** Délai avant d'afficher le skeleton : sous ce seuil, le chargement reste invisible. */
  private static readonly SKELETON_DELAY_MS = 180;
  /** Scope de persistance des filtres (`pvzf.filters.forum`). */
  private static readonly PREFS_SCOPE = 'forum';
  /** Sentinelle « toutes langues » du sélecteur de langue de contenu. */
  public static readonly ALL_LANGUAGES = 'all';

  /** Tris du forum : Récent / Plus aimé (score net) / Aucune réponse. */
  public readonly sortOptions: readonly SortOption[] = [
    { value: 'Recent', labelKey: 'forum.sort.recent' },
    { value: 'Top', labelKey: 'forum.sort.top' },
    { value: 'Unanswered', labelKey: 'forum.sort.unanswered' },
  ];

  /** Aucun tri secondaire hors segments pour le forum. */
  public readonly extraSortOptions: readonly SortOption[] = [];

  /** Langues proposées au filtre (backend si dispo, sinon repli statique). */
  public readonly languageOptions = computed<LanguageDto[]>(() => {
    const fromApi = this.language.languages();
    if (fromApi.length > 0) return fromApi;
    return SUPPORTED_LANGUAGES.map((code) => ({
      code,
      nativeName: NATIVE_NAMES[code] ?? code,
      englishName: code,
    }));
  });

  /** Options du filtre langue : « toutes » puis noms natifs. */
  public readonly languageSelectOptions = computed<SelectOption<string>[]>(() => [
    { value: TopicListComponent.ALL_LANGUAGES, labelKey: 'forum.allLanguages' },
    ...languageOptions(this.languageOptions()),
  ]);

  public readonly topics = signal<TopicListItem[]>([]);
  public readonly categories = signal<CategoryDto[]>([]);
  /** Options du filtre catégorie : « toutes » (valeur vide) puis catégories par slug. */
  public readonly categorySelectOptions = computed<SelectOption<string>[]>(() => [
    { value: '', labelKey: 'forum.allCategories' },
    ...this.categories().map((cat) => ({ value: cat.slug, labelKey: categoryLabelKey(cat.slug), label: cat.name })),
  ]);
  public readonly total = signal<number>(0);

  public readonly loading = signal<boolean>(false);
  public readonly hasError = signal<boolean>(false);
  /**
   * Affichage du skeleton, temporisé : un chargement plus court que le délai
   * (réponse rapide) ne déclenche jamais le skeleton, évitant le flash des
   * surfaces claires apparu/disparu en un frame.
   */
  public readonly skeleton = signal<boolean>(false);

  // Filtres — le forum ne liste que des questions (les tutoriels ont leur propre section).
  public readonly type = signal<TypeFilter>('question');
  public readonly category = signal<string | undefined>(undefined);
  public readonly tag = signal<string | undefined>(undefined);
  public readonly search = signal<string>('');
  public readonly sort = signal<TopicSort>('Recent');
  public readonly limit = signal<number>(20);
  public readonly offset = signal<number>(0);
  /**
   * Onglet actif (PP-F1) : `'questions'` (publiées) ou `'drafts'` (brouillons de
   * l'appelant). État explicite et exclusif — jamais de fusion des deux jeux de
   * données : changer d'onglet réinitialise la pagination et relance une requête
   * dédiée avec les bons paramètres serveur.
   */
  public readonly activeTab = signal<ForumTab>('questions');
  /** Vue brouillons active ET utilisateur connecté (l'onglet est masqué sinon). */
  public readonly isDraftsTab = computed(() => this.activeTab() === 'drafts' && this.isLogged());
  /** Nombre de brouillons de l'utilisateur (badge de l'onglet), -1 tant qu'inconnu. */
  public readonly draftsCount = signal<number>(-1);
  /** Filtre par langue du contenu : code BCP-47 ou ALL_LANGUAGES. */
  public readonly languageFilter = signal<LanguageFilter>(TopicListComponent.ALL_LANGUAGES);
  /** Masque les questions résolues (réponse acceptée). Désactivé par défaut. */
  public readonly hideResolved = signal<boolean>(false);

  protected readonly pageParam = TopicListComponent.PAGE_PARAM;

  public readonly isLogged = computed(() => this.auth.isLoggedSignal());
  /** Création de topic interdite pour un compte gelé (le back refuse aussi). */
  public readonly canCreate = computed(() => this.auth.isLoggedSignal() && !this.auth.isFrozenSignal());

  /** Vrai si le tri courant est un des segments primaires (sinon : menu « plus »). */
  public readonly isPrimarySort = computed(() =>
    this.sortOptions.some((o) => o.value === this.sort())
  );

  /** Badge de l'onglet brouillons : null tant qu'inconnu ou vide. */
  public readonly draftsBadge = computed(() => {
    const count = this.draftsCount();
    return count > 0 ? count : null;
  });

  /**
   * Vrai si un filtre restreint la liste (recherche, tag, categorie, langue ciblee,
   * masquage des resolues). Distingue le « vide global » (aucun sujet) du « vide
   * pour ces filtres » : choisit la mascotte et le message de l'etat vide.
   */
  public readonly hasActiveFilters = computed<boolean>(() =>
    this.search().trim().length > 0 ||
    this.tag() !== undefined ||
    this.category() !== undefined ||
    this.hideResolved() ||
    this.languageFilter() !== TopicListComponent.ALL_LANGUAGES
  );

  public readonly currentPage = computed(() =>
    Math.floor(this.offset() / this.limit()) + 1
  );

  public readonly pageCount = computed(() => {
    const limit = this.limit();
    return limit > 0 ? Math.max(1, Math.ceil(this.total() / limit)) : 1;
  });

  public readonly canPrev = computed(() => this.offset() > 0);

  public readonly canNext = computed(() =>
    this.offset() + this.limit() < this.total()
  );

  public readonly rangeStart = computed(() =>
    this.total() === 0 ? 0 : this.offset() + 1
  );

  public readonly rangeEnd = computed(() =>
    Math.min(this.offset() + this.limit(), this.total())
  );

  private searchDebounce: ReturnType<typeof setTimeout> | null = null;
  private skeletonTimer: ReturnType<typeof setTimeout> | null = null;

  async ngOnInit(): Promise<void> {
    this.restorePrefs();
    // La page vient de l'URL (`?page=N`) : rendue côté serveur et suivie ensuite
    // (liens de pagination, précédent/suivant du navigateur).
    this.offset.set(this.offsetFromParams(this.route.snapshot.queryParamMap));
    this.route.queryParamMap
      .pipe(skip(1), takeUntilDestroyed(this.destroyRef))
      .subscribe((params) => {
        const offset = this.offsetFromParams(params);
        if (offset === this.offset()) return;
        this.offset.set(offset);
        void this.loadTopics();
      });
    await Promise.all([this.loadCategories(), this.loadTopics(), this.refreshDraftsCount()]);
  }

  /** Offset correspondant au paramètre `page` (1-based ; invalide ou absent => 0). */
  private offsetFromParams(params: ParamMap): number {
    const page = Number.parseInt(params.get(TopicListComponent.PAGE_PARAM) ?? '', 10);
    return Number.isInteger(page) && page > 1 ? (page - 1) * this.limit() : 0;
  }

  /** Reflète la page courante dans l'URL (sans paramètre en page 1). */
  private syncPageParam(): void {
    const page = this.currentPage();
    const current = this.route.snapshot.queryParamMap.get(TopicListComponent.PAGE_PARAM);
    if ((current ?? '1') === String(page)) return;
    void this.router.navigate([], {
      relativeTo: this.route,
      queryParams: { [TopicListComponent.PAGE_PARAM]: page > 1 ? page : null },
      queryParamsHandling: 'merge',
    });
  }

  /**
   * Restaure langue de filtrage / tri / pagination depuis `pvzf.filters.forum`.
   * Défaut de la langue de filtrage = langue détectée à la 1re visite (figée),
   * désormais découplée de la langue d'interface : changer l'UI n'altère plus
   * ce filtre.
   */
  private restorePrefs(): void {
    const prefs = this.filterPrefs.get<ForumFilterPrefs>(TopicListComponent.PREFS_SCOPE, {
      lang: this.language.detectedLang() || TopicListComponent.ALL_LANGUAGES,
      sort: 'Recent',
      perPage: 20,
      status: 'questions',
      hideResolved: false,
    });
    this.languageFilter.set(prefs.lang);
    this.sort.set(prefs.sort);
    this.limit.set(prefs.perPage);
    this.hideResolved.set(prefs.hideResolved);
    // Onglet brouillons restauré uniquement pour un utilisateur connecté : une pref
    // 'drafts' persistée retombe sur 'questions' tant qu'on n'est pas authentifié.
    this.activeTab.set(prefs.status === 'drafts' && this.isLogged() ? 'drafts' : 'questions');
  }

  /**
   * Total des brouillons de l'utilisateur courant pour le badge de l'onglet,
   * scopé à la langue de contenu courante (le badge doit refléter ce que la
   * vue « Mes brouillons » affichera réellement sous le filtre actif).
   */
  private async refreshDraftsCount(): Promise<void> {
    if (!this.isLogged()) {
      this.draftsCount.set(-1);
      return;
    }
    try {
      const result = await firstValueFrom(
        this.topicService.listMyDrafts(1, 0, this.languageQueryPart()),
      );
      this.draftsCount.set(result.total);
    } catch (error) {
      console.error(error);
    } finally {
      this.cdr.markForCheck();
    }
  }

  /** Partie « langue » de la requête, partagée entre la liste et le compteur de brouillons. */
  private languageQueryPart(): Pick<TopicQuery, 'allLanguages' | 'language'> {
    const allLanguages = this.languageFilter() === TopicListComponent.ALL_LANGUAGES;
    return {
      allLanguages: allLanguages || undefined,
      language: allLanguages ? undefined : this.languageFilter(),
    };
  }

  ngOnDestroy(): void {
    this.clearSearchDebounce();
    this.clearSkeletonTimer();
  }

  private async loadCategories(): Promise<void> {
    try {
      // Cache de transfert appliqué sans céder la main (cf. firstValueSync).
      const pending = firstValueSync(this.categoryService.list());
      const categories = pending instanceof Promise ? await pending : pending;
      this.categories.set(categories);
    } catch (error) {
      console.error(error);
      this.toaster.error(apiErrorMessage(error) ?? this.translate.instant('forum.error.loadCategories'));
    } finally {
      this.cdr.markForCheck();
    }
  }

  public async loadTopics(): Promise<void> {
    this.loading.set(true);
    this.hasError.set(false);
    // Skeleton seulement si rien n'est affichable et si le chargement traîne :
    // une réponse rapide ne fera pas clignoter les surfaces claires.
    this.scheduleSkeleton();

    // Exclusivité stricte : la vue brouillons impose mine=true + status=draft
    // (le back ne renvoie alors QUE les brouillons de l'appelant) ; toute autre
    // vue laisse mine/status indéfinis et le serveur force Published. Aucune
    // fusion en mémoire — un seul jeu de données par onglet.
    const mine = this.isDraftsTab();
    const query: TopicQuery = {
      limit: this.limit(),
      offset: this.offset(),
      type: this.type(),
      category: this.category(),
      tag: this.tag(),
      search: this.search().trim() || undefined,
      sort: this.sort(),
      mine: mine || undefined,
      status: mine ? 'draft' : undefined,
      hideResolved: this.hideResolved() || undefined,
      ...this.languageQueryPart(),
    };

    try {
      // Cache de transfert appliqué sans céder la main : le 1er rendu client reprend la
      // liste rendue par le serveur (cf. firstValueSync).
      const pending = firstValueSync(this.topicService.list(query));
      const result = pending instanceof Promise ? await pending : pending;
      this.topics.set(result.items);
      this.total.set(result.total);
      // En vue brouillons, le total reflète directement le compteur de l'onglet.
      if (mine) this.draftsCount.set(result.total);
      // JSON-LD et SEO de pagination mis a jour apres chaque chargement (vue questions).
      if (!mine) {
        this.updateJsonLd(result.items);
        this.updatePaginationSeo(result.items.length);
      }
    } catch (error) {
      console.error(error);
      this.hasError.set(true);
      // Rendu serveur sans données : 503 (à retenter) plutôt qu'une liste vide indexée.
      this.responseStatus.unavailable();
      this.toaster.error(apiErrorMessage(error) ?? this.translate.instant('forum.error.loadTopics'));
    } finally {
      this.cancelSkeleton();
      this.loading.set(false);
      this.cdr.markForCheck();
    }
  }

  /** Programme l'apparition différée du skeleton (uniquement quand la liste est vide). */
  private scheduleSkeleton(): void {
    this.clearSkeletonTimer();
    if (this.topics().length > 0) return; // liste existante : on garde le voile is-refreshing
    this.skeletonTimer = setTimeout(() => {
      this.skeletonTimer = null;
      this.skeleton.set(true);
      this.cdr.markForCheck();
    }, TopicListComponent.SKELETON_DELAY_MS);
  }

  /** Annule le skeleton en attente et le masque (réponse arrivée). */
  private cancelSkeleton(): void {
    this.clearSkeletonTimer();
    this.skeleton.set(false);
  }

  private clearSkeletonTimer(): void {
    if (this.skeletonTimer !== null) {
      clearTimeout(this.skeletonTimer);
      this.skeletonTimer = null;
    }
  }

  // --- Filtres (tout changement remet offset=0 et recharge) ---

  /**
   * Sélectionne un onglet (PP-F1). No-op si déjà actif. Le passage à `drafts`
   * exige d'être connecté (l'onglet est masqué sinon). Réinitialise la pagination,
   * persiste le choix et relance une requête dédiée — jamais de fusion des deux
   * jeux de données.
   */
  public async selectTab(tab: ForumTab): Promise<void> {
    if (tab === this.activeTab()) return;
    if (tab === 'drafts' && !this.isLogged()) return;
    this.activeTab.set(tab);
    this.filterPrefs.patch<ForumFilterPrefs>(TopicListComponent.PREFS_SCOPE, { status: tab });
    await this.reloadFromStart();
    // En quittant la vue brouillons, le total ne porte plus le compteur : on rafraîchit.
    if (tab === 'questions') await this.refreshDraftsCount();
  }

  /** Revient à l'onglet des questions publiées. */
  public showQuestions(): Promise<void> {
    return this.selectTab('questions');
  }

  /** Bascule vers l'onglet « Mes brouillons » (utilisateur connecté requis). */
  public showDrafts(): Promise<void> {
    return this.selectTab('drafts');
  }

  public onCategoryChange(value: string): void {
    this.category.set(value || undefined);
    void this.reloadFromStart();
  }

  public async setSort(value: TopicSort): Promise<void> {
    if (this.sort() === value) return;
    this.sort.set(value);
    this.filterPrefs.patch<ForumFilterPrefs>(TopicListComponent.PREFS_SCOPE, { sort: value });
    await this.reloadFromStart();
  }

  public onLanguageFilterChange(value: string): void {
    void this.changeLanguageFilter(value);
  }

  /**
   * Applique un changement de filtre langue : persiste, recharge la liste, puis
   * resynchronise le badge brouillons hors vue « Mes brouillons » (en vue
   * brouillons, loadTopics porte déjà le compteur via result.total).
   */
  private async changeLanguageFilter(value: string): Promise<void> {
    this.languageFilter.set(value);
    this.filterPrefs.patch<ForumFilterPrefs>(TopicListComponent.PREFS_SCOPE, { lang: value });
    await this.reloadFromStart();
    if (!this.isDraftsTab()) await this.refreshDraftsCount();
  }

  public onSearchInput(event: Event): void {
    const value = (event.target as HTMLInputElement).value;
    this.search.set(value);
    this.clearSearchDebounce();
    this.searchDebounce = setTimeout(() => {
      void this.reloadFromStart();
    }, TopicListComponent.SEARCH_DEBOUNCE_MS);
  }

  public clearTag(): void {
    if (!this.tag()) return;
    this.tag.set(undefined);
    void this.reloadFromStart();
  }

  public selectTag(tag: string): void {
    if (this.tag() === tag) return;
    this.tag.set(tag);
    void this.reloadFromStart();
  }

  public async setHideResolved(checked: boolean): Promise<void> {
    if (this.hideResolved() === checked) return;
    this.hideResolved.set(checked);
    this.filterPrefs.patch<ForumFilterPrefs>(TopicListComponent.PREFS_SCOPE, { hideResolved: checked });
    await this.reloadFromStart();
  }

  // --- Pagination ---

  public async prevPage(): Promise<void> {
    if (!this.canPrev()) return;
    this.offset.set(Math.max(0, this.offset() - this.limit()));
    await this.loadTopics();
  }

  public async nextPage(): Promise<void> {
    if (!this.canNext()) return;
    this.offset.set(this.offset() + this.limit());
    await this.loadTopics();
  }

  /** Saut direct vers une page (1-based) depuis la pagination numerotee. */
  public async goToPage(page: number): Promise<void> {
    const target = Math.max(1, page);
    const nextOffset = (target - 1) * this.limit();
    if (nextOffset === this.offset()) return;
    this.offset.set(nextOffset);
    this.syncPageParam();
    await this.loadTopics();
  }

  /** Efface la recherche (bouton ✕) et recharge si un terme etait actif. */
  public clearSearch(): void {
    if (this.search().length === 0) return;
    this.search.set('');
    this.clearSearchDebounce();
    void this.reloadFromStart();
  }

  private async reloadFromStart(): Promise<void> {
    this.offset.set(0);
    this.syncPageParam();
    await this.loadTopics();
  }

  private clearSearchDebounce(): void {
    if (this.searchDebounce !== null) {
      clearTimeout(this.searchDebounce);
      this.searchDebounce = null;
    }
  }

  // --- Helpers template ---

  public trackBySlug(_index: number, topic: TopicListItem): string {
    return topic.slug;
  }

  /**
   * Pages 2+ : URL canonique propre (`?page=N`, jamais la page 1), titre distinct et
   * pas d'alternates hreflang (les listes par langue ne sont pas des traductions).
   * Page hors plage (aucun sujet) : 404 + noindex plutot qu'une liste vide indexee.
   */
  private updatePaginationSeo(itemCount: number): void {
    const page = this.currentPage();
    if (page <= 1) return;

    if (itemCount === 0) {
      this.responseStatus.notFound();
      this.metaService.updateRobots(NOINDEX_ROBOTS);
      this.metaService.removeCanonical();
      this.metaService.updateAlternates([]);
      return;
    }

    const url = buildSiteUrl(
      `/${this.language.current()}/forum?${TopicListComponent.PAGE_PARAM}=${page}`,
    );
    const title = `${this.translate.instant('seo.forum.title')} - ${this.translate.instant(
      'seo.pagination.page',
      { page },
    )} - ${siteConfig.name}`;
    this.metaService.updateTitle(title);
    this.metaService.updateOgTitle(title);
    this.metaService.updateTwitterTitle(title);
    this.metaService.updateCanonical(url);
    this.metaService.updateOgUrl(url);
    this.metaService.updateAlternates([]);
    this.metaService.updateOgLocaleAlternates([]);
  }

  /** Emet les blocs JSON-LD BreadcrumbList + ItemList pour la page liste du forum. */
  private updateJsonLd(topics: TopicListItem[]): void {
    const lang = this.language.current();
    const homeUrl = buildSiteUrl(`/${lang}`);
    const forumUrl = buildSiteUrl(`/${lang}/forum`);

    this.metaService.setJsonLd('forum-breadcrumb', {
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
          name: this.translate.instant('nav.forum'),
          item: forumUrl,
        },
      ],
    });

    if (topics.length > 0) {
      this.metaService.setJsonLd('forum-itemlist', {
        '@context': 'https://schema.org',
        '@type': 'ItemList',
        name: siteConfig.name + ' - ' + this.translate.instant('nav.forum'),
        itemListElement: topics.map((t, index) => ({
          '@type': 'ListItem',
          position: this.offset() + index + 1,
          name: t.title,
          url: buildSiteUrl(`/${t.language}/forum/${t.slug}`),
        })),
      });
    } else {
      this.metaService.setJsonLd('forum-itemlist', null);
    }
  }
}
