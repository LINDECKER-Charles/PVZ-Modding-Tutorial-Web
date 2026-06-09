import {
  ChangeDetectionStrategy,
  ChangeDetectorRef,
  Component,
  OnDestroy,
  OnInit,
  computed,
  effect,
  inject,
  signal,
  untracked,
} from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { RouterLink } from '@angular/router';
import { TranslateModule } from '@ngx-translate/core';

import { TopicCardComponent } from '../topic-card/topic-card';
import { CheckboxComponent } from '../../shared/checkbox/checkbox.component';
import { PageHeadComponent } from '../../shared/page-head/page-head';
import { EmptyStateComponent } from '../../shared/empty-state/empty-state';
import { SkeletonCardComponent } from '../../shared/skeleton/skeleton-card';
import { PaginationComponent } from '../../shared/pagination/pagination';
import { TopicService } from '../../../services/request/forum/topic.service';
import { ForumCategoryService } from '../../../services/request/forum/forum-category.service';
import { AuthService } from '../../../services/request/auth.service';
import { LanguageService } from '../../../services/core/language';
import { ToastService } from '../../../services/toaster/toast.service';
import {
  CategoryDto,
  TopicListItem,
  TopicQuery,
  TopicSort,
  TopicType,
} from '../../../models/forum/forum.model';
import { LanguageDto, NATIVE_NAMES, SUPPORTED_LANGUAGES } from '../../../models/i18n/i18n.model';
import { LocLinkPipe } from '../../../pipes/loc-link.pipe';

type TypeFilter = TopicType | undefined;
/** Valeur du filtre langue : un code BCP-47, ou 'all' pour « toutes les langues ». */
type LanguageFilter = string;

interface SortOption {
  value: TopicSort;
  labelKey: string;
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
  private readonly toaster = inject(ToastService);
  private readonly cdr = inject(ChangeDetectorRef);

  private static readonly SEARCH_DEBOUNCE_MS = 300;
  /** Délai avant d'afficher le skeleton : sous ce seuil, le chargement reste invisible. */
  private static readonly SKELETON_DELAY_MS = 180;
  private static readonly LANG_FILTER_KEY = 'topic-lang-filter';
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

  public readonly topics = signal<TopicListItem[]>([]);
  public readonly categories = signal<CategoryDto[]>([]);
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
  /** Bascule « Mes brouillons » : n'affiche que les brouillons de l'utilisateur courant. */
  public readonly myDraftsOnly = signal<boolean>(false);
  /** Nombre de brouillons de l'utilisateur (badge de l'onglet), -1 tant qu'inconnu. */
  public readonly draftsCount = signal<number>(-1);
  /** Filtre par langue du contenu : code BCP-47 ou ALL_LANGUAGES. */
  public readonly languageFilter = signal<LanguageFilter>(TopicListComponent.ALL_LANGUAGES);
  /** Masque les questions résolues (réponse acceptée). Désactivé par défaut. */
  public readonly hideResolved = signal<boolean>(false);

  public readonly ALL_LANGUAGES = TopicListComponent.ALL_LANGUAGES;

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
  /** Suivi de la langue d'UI pour ne réagir qu'aux vrais changements (pas au run initial). */
  private trackedLanguage: string | null = null;

  constructor() {
    // Changer la langue d'UI (nav bar) aligne le filtre de contenu, sauf si l'utilisateur
    // a explicitement choisi « toutes langues » (échappatoire volontaire à préserver).
    effect(() => {
      const lang = this.language.current();
      untracked(() => {
        if (this.trackedLanguage === null) {
          this.trackedLanguage = lang; // run initial : ngOnInit gère déjà le filtre de départ
          return;
        }
        if (this.trackedLanguage === lang) return;
        this.trackedLanguage = lang;

        const filter = this.languageFilter();
        if (filter === TopicListComponent.ALL_LANGUAGES || filter === lang) return;

        void this.changeLanguageFilter(lang);
      });
    });
  }

  async ngOnInit(): Promise<void> {
    this.languageFilter.set(this.initialLanguageFilter());
    await Promise.all([this.loadCategories(), this.loadTopics(), this.refreshDraftsCount()]);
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

  /**
   * Filtre langue initial : dernier choix persisté, sinon langue de l'utilisateur
   * (pré-réglage demandé par la spec §6.5). Fallback : « toutes langues ».
   */
  private initialLanguageFilter(): LanguageFilter {
    const stored = this.readStoredLanguageFilter();
    if (stored) return stored;
    return this.language.current() || TopicListComponent.ALL_LANGUAGES;
  }

  private readStoredLanguageFilter(): LanguageFilter | null {
    try {
      return localStorage.getItem(TopicListComponent.LANG_FILTER_KEY);
    } catch {
      return null;
    }
  }

  ngOnDestroy(): void {
    this.clearSearchDebounce();
    this.clearSkeletonTimer();
  }

  private async loadCategories(): Promise<void> {
    try {
      const categories = await firstValueFrom(this.categoryService.list());
      this.categories.set(categories);
    } catch (error: any) {
      console.error(error);
      this.toaster.error(error?.error?.message ?? 'Impossible de charger les catégories.');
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

    const mine = this.myDraftsOnly() && this.isLogged();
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
      const result = await firstValueFrom(this.topicService.list(query));
      this.topics.set(result.items);
      this.total.set(result.total);
      // En vue brouillons, le total reflète directement le compteur de l'onglet.
      if (mine) this.draftsCount.set(result.total);
    } catch (error: any) {
      console.error(error);
      this.hasError.set(true);
      this.toaster.error(error?.error?.message ?? 'Impossible de charger les sujets.');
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

  /** Revient à la liste des questions (quitte la vue « Mes brouillons » si active). */
  public async showQuestions(): Promise<void> {
    if (!this.myDraftsOnly()) return;
    this.myDraftsOnly.set(false);
    await this.reloadFromStart();
    await this.refreshDraftsCount();
  }

  public onCategoryChange(event: Event): void {
    const value = (event.target as HTMLSelectElement).value;
    this.category.set(value || undefined);
    void this.reloadFromStart();
  }

  public async setSort(value: TopicSort): Promise<void> {
    if (this.sort() === value) return;
    this.sort.set(value);
    await this.reloadFromStart();
  }

  public onLanguageFilterChange(event: Event): void {
    const value = (event.target as HTMLSelectElement).value;
    void this.changeLanguageFilter(value);
  }

  /**
   * Applique un changement de filtre langue : persiste, recharge la liste, puis
   * resynchronise le badge brouillons hors vue « Mes brouillons » (en vue
   * brouillons, loadTopics porte déjà le compteur via result.total).
   */
  private async changeLanguageFilter(value: string): Promise<void> {
    this.languageFilter.set(value);
    this.persistLanguageFilter(value);
    await this.reloadFromStart();
    if (!this.myDraftsOnly()) await this.refreshDraftsCount();
  }

  private persistLanguageFilter(value: string): void {
    try {
      localStorage.setItem(TopicListComponent.LANG_FILTER_KEY, value);
    } catch {
      /* stockage indisponible : on ignore */
    }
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
    await this.reloadFromStart();
  }

  public async toggleMyDrafts(): Promise<void> {
    if (!this.isLogged()) return;
    const next = !this.myDraftsOnly();
    this.myDraftsOnly.set(next);
    await this.reloadFromStart();
    // En quittant la vue brouillons, le total ne porte plus le compteur : on rafraîchit.
    if (!next) await this.refreshDraftsCount();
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
}
