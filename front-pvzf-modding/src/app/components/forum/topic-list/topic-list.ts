import {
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
import { DatePipe } from '@angular/common';
import { firstValueFrom } from 'rxjs';
import { RouterLink } from '@angular/router';
import { TranslateModule } from '@ngx-translate/core';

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
  UserPreview,
} from '../../../models/forum/forum.model';
import { LanguageDto, NATIVE_NAMES, SUPPORTED_LANGUAGES } from '../../../models/i18n/i18n.model';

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
  imports: [RouterLink, DatePipe, TranslateModule],
  templateUrl: './topic-list.html',
  styleUrl: './topic-list.css',
})
export class TopicListComponent implements OnInit, OnDestroy {

  private readonly topicService = inject(TopicService);
  private readonly categoryService = inject(ForumCategoryService);
  private readonly auth = inject(AuthService);
  private readonly language = inject(LanguageService);
  private readonly toaster = inject(ToastService);
  private readonly cdr = inject(ChangeDetectorRef);

  private static readonly SEARCH_DEBOUNCE_MS = 300;
  private static readonly LANG_FILTER_KEY = 'topic-lang-filter';
  /** Sentinelle « toutes langues » du sélecteur de langue de contenu. */
  public static readonly ALL_LANGUAGES = 'all';

  public readonly sortOptions: readonly SortOption[] = [
    { value: 'Recent', labelKey: 'forum.sort.recent' },
    { value: 'Popular', labelKey: 'forum.sort.popular' },
    { value: 'MostCommented', labelKey: 'forum.sort.mostCommented' },
  ];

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

  // Filtres
  public readonly type = signal<TypeFilter>(undefined);
  public readonly category = signal<string | undefined>(undefined);
  public readonly tag = signal<string | undefined>(undefined);
  public readonly search = signal<string>('');
  public readonly sort = signal<TopicSort>('Recent');
  public readonly limit = signal<number>(20);
  public readonly offset = signal<number>(0);
  /** Bascule « Mes brouillons » : n'affiche que les brouillons de l'utilisateur courant. */
  public readonly myDraftsOnly = signal<boolean>(false);
  /** Filtre par langue du contenu : code BCP-47 ou ALL_LANGUAGES. */
  public readonly languageFilter = signal<LanguageFilter>(TopicListComponent.ALL_LANGUAGES);

  public readonly ALL_LANGUAGES = TopicListComponent.ALL_LANGUAGES;

  public readonly isLogged = computed(() => this.auth.isLoggedSignal());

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

        this.languageFilter.set(lang);
        this.persistLanguageFilter(lang);
        void this.reloadFromStart();
      });
    });
  }

  async ngOnInit(): Promise<void> {
    this.languageFilter.set(this.initialLanguageFilter());
    await Promise.all([this.loadCategories(), this.loadTopics()]);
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

    const mine = this.myDraftsOnly() && this.isLogged();
    const allLanguages = this.languageFilter() === TopicListComponent.ALL_LANGUAGES;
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
      allLanguages: allLanguages || undefined,
      language: allLanguages ? undefined : this.languageFilter(),
    };

    try {
      const result = await firstValueFrom(this.topicService.list(query));
      this.topics.set(result.items);
      this.total.set(result.total);
    } catch (error: any) {
      console.error(error);
      this.hasError.set(true);
      this.toaster.error(error?.error?.message ?? 'Impossible de charger les sujets.');
    } finally {
      this.loading.set(false);
      this.cdr.markForCheck();
    }
  }

  // --- Filtres (tout changement remet offset=0 et recharge) ---

  public async setType(value: TypeFilter): Promise<void> {
    if (this.type() === value) return;
    this.type.set(value);
    await this.reloadFromStart();
  }

  public onCategoryChange(event: Event): void {
    const value = (event.target as HTMLSelectElement).value;
    this.category.set(value || undefined);
    void this.reloadFromStart();
  }

  public onSortChange(event: Event): void {
    const value = (event.target as HTMLSelectElement).value as TopicSort;
    this.sort.set(value);
    void this.reloadFromStart();
  }

  public onLanguageFilterChange(event: Event): void {
    const value = (event.target as HTMLSelectElement).value;
    this.languageFilter.set(value);
    this.persistLanguageFilter(value);
    void this.reloadFromStart();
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

  public async toggleMyDrafts(): Promise<void> {
    if (!this.isLogged()) return;
    this.myDraftsOnly.update((v) => !v);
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

  public authorName(author?: UserPreview): string {
    if (!author) return 'Anonyme';
    return author.username?.trim() || author.slug;
  }

  public typeLabel(type: TopicType): string {
    return type === 'question' ? 'Question' : 'Tutoriel';
  }

  public trackBySlug(_index: number, topic: TopicListItem): string {
    return topic.slug;
  }
}
