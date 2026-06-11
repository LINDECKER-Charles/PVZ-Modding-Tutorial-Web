import {
  ChangeDetectionStrategy,
  Component,
  OnDestroy,
  OnInit,
  computed,
  inject,
  signal,
} from '@angular/core';
import { RouterLink, ActivatedRoute, Router } from '@angular/router';
import { TranslateModule } from '@ngx-translate/core';
import { firstValueFrom } from 'rxjs';

import { TopicCardComponent } from '../../forum/topic-card/topic-card';
import { SearchService } from '../../../services/request/search/search.service';
import { TopicService } from '../../../services/request/forum/topic.service';
import { LanguageService } from '../../../services/core/language';
import {
  LessonSearchItem,
  SearchResult,
  SearchScope,
  SearchTag,
} from '../../../models/search/search.model';
import { TopicListItem } from '../../../models/forum/forum.model';
import { LocLinkPipe } from '../../../pipes/loc-link.pipe';
import { PvzfSpriteComponent } from '../../shared/pvzf-sprite/pvzf-sprite';
import { spriteAvif, spriteWebp } from '../../../services/utils/sprite-derivatives';

interface ScopeOption {
  value: SearchScope;
  labelKey: string;
  /** Asset filename under assets/pvzf/ rendered as a decorative icon. */
  icon?: string;
}

/** Tag enrichi d'un palier de taille (1..4) pour le nuage. */
interface SizedTag extends SearchTag {
  bucket: number;
}

@Component({
  selector: 'app-discovery',
  standalone: true,
  imports: [RouterLink, TranslateModule, TopicCardComponent,  LocLinkPipe, PvzfSpriteComponent],
  templateUrl: './discovery.html',
  styleUrl: './discovery.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class DiscoveryComponent implements OnInit, OnDestroy {

  private readonly searchService = inject(SearchService);
  private readonly topicService = inject(TopicService);
  private readonly language = inject(LanguageService);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);

  private static readonly DEBOUNCE_MS = 250;
  private static readonly HOT_LIMIT = 6;
  private static readonly RESULT_LIMIT = 20;

  public readonly scopeOptions: readonly ScopeOption[] = [
    { value: 'all', labelKey: 'search.scope.all' },
    { value: 'tutorial', labelKey: 'search.scope.tutorial', icon: 'book.png' },
    { value: 'forum', labelKey: 'search.scope.forum', icon: 'panneau.png' },
  ];

  public readonly query = signal<string>('');
  public readonly scope = signal<SearchScope>('all');

  public readonly lessons = signal<LessonSearchItem[]>([]);
  public readonly topics = signal<TopicListItem[]>([]);
  public readonly tags = signal<SizedTag[]>([]);
  public readonly hotTopics = signal<TopicListItem[]>([]);

  public readonly loading = signal<boolean>(false);
  public readonly hasError = signal<boolean>(false);

  /** Vrai quand une requête textuelle est active (sinon vue « découverte »). */
  public readonly hasQuery = computed(() => this.query().trim().length > 0);

  public readonly showLessons = computed(
    () => this.scope() !== 'forum' && this.lessons().length > 0,
  );
  public readonly showTopics = computed(
    () => this.scope() !== 'tutorial' && this.topics().length > 0,
  );
  public readonly isEmptyResult = computed(
    () => this.hasQuery() && !this.loading() && !this.hasError()
      && this.lessons().length === 0 && this.topics().length === 0,
  );

  /** URL de création de sujet pré-remplie avec la requête courante. */
  public readonly askParams = computed(() => {
    const q = this.query().trim();
    return q ? { title: q } : {};
  });

  private debounceHandle: ReturnType<typeof setTimeout> | null = null;

  async ngOnInit(): Promise<void> {
    const params = this.route.snapshot.queryParamMap;
    this.query.set(params.get('q') ?? '');
    this.scope.set(this.normalizeScope(params.get('scope')));
    await this.runSearch();
  }

  ngOnDestroy(): void {
    this.clearDebounce();
  }

  // --- Saisie ---

  public onInput(event: Event): void {
    const value = (event.target as HTMLInputElement).value;
    this.query.set(value);
    this.scheduleSearch();
  }

  public clearQuery(): void {
    if (this.query().length === 0) return;
    this.query.set('');
    this.clearDebounce();
    void this.runSearch();
  }

  public setScope(value: SearchScope): void {
    if (this.scope() === value) return;
    this.scope.set(value);
    void this.runSearch();
  }

  public selectTag(tag: string): void {
    this.query.set(tag);
    this.clearDebounce();
    void this.runSearch();
  }

  public retry(): void {
    void this.runSearch();
  }

  // --- Recherche ---

  private scheduleSearch(): void {
    this.clearDebounce();
    this.debounceHandle = setTimeout(() => {
      void this.runSearch();
    }, DiscoveryComponent.DEBOUNCE_MS);
  }

  private async runSearch(): Promise<void> {
    this.syncUrl();
    this.loading.set(true);
    this.hasError.set(false);

    const q = this.query().trim();
    const lang = this.language.current() || undefined;

    try {
      const tasks: [Promise<SearchResult>, Promise<TopicListItem[]>] = [
        firstValueFrom(
          this.searchService.search(q, this.scope(), lang, DiscoveryComponent.RESULT_LIMIT),
        ),
        q.length === 0 ? this.loadHotTopics(lang) : Promise.resolve<TopicListItem[]>([]),
      ];

      const [result, hot] = await Promise.all(tasks);

      this.lessons.set(result.lessons ?? []);
      this.topics.set(result.topics ?? []);
      this.tags.set(this.bucketize(result.tags ?? []));
      if (q.length === 0) this.hotTopics.set(hot);
      else this.hotTopics.set([]);
    } catch {
      this.hasError.set(true);
    } finally {
      this.loading.set(false);
    }
  }

  private async loadHotTopics(lang?: string): Promise<TopicListItem[]> {
    try {
      const result = await firstValueFrom(
        this.topicService.list({
          sort: 'Hot',
          limit: DiscoveryComponent.HOT_LIMIT,
          allLanguages: !lang || undefined,
          language: lang,
        }),
      );
      return result.items;
    } catch {
      return [];
    }
  }

  /**
   * Répartit les tags en 4 paliers de taille selon leur volume (échelle relative
   * au max courant). Bornée pour garder un contraste AA à toutes les tailles.
   */
  private bucketize(tags: SearchTag[]): SizedTag[] {
    if (tags.length === 0) return [];
    const max = Math.max(...tags.map((t) => t.count));
    if (max <= 0) return tags.map((t) => ({ ...t, bucket: 1 }));
    return tags.map((t) => {
      const ratio = t.count / max;
      const bucket = ratio > 0.75 ? 4 : ratio > 0.5 ? 3 : ratio > 0.25 ? 2 : 1;
      return { ...t, bucket };
    });
  }

  private syncUrl(): void {
    const q = this.query().trim();
    void this.router.navigate([], {
      relativeTo: this.route,
      queryParams: {
        q: q.length > 0 ? q : null,
        scope: this.scope() !== 'all' ? this.scope() : null,
      },
      queryParamsHandling: 'merge',
      replaceUrl: true,
    });
  }

  private normalizeScope(value: string | null): SearchScope {
    return value === 'tutorial' || value === 'forum' ? value : 'all';
  }

  private clearDebounce(): void {
    if (this.debounceHandle !== null) {
      clearTimeout(this.debounceHandle);
      this.debounceHandle = null;
    }
  }

  /** Source PNG (fallback `<img>`) de l'icône de scope. */
  public iconSrc(option: ScopeOption): string {
    return `assets/pvzf/${option.icon}`;
  }

  /** Dérivé AVIF pré-généré de l'icône de scope (ou null si pas un PNG). */
  public iconAvif(option: ScopeOption): string | null {
    return spriteAvif(this.iconSrc(option));
  }

  /** Dérivé WebP pré-généré de l'icône de scope (ou null si pas un PNG). */
  public iconWebp(option: ScopeOption): string | null {
    return spriteWebp(this.iconSrc(option));
  }

  public trackTag(_index: number, tag: SizedTag): string {
    return tag.tag;
  }

  public trackLesson(_index: number, lesson: LessonSearchItem): string {
    return lesson.slug;
  }

  public trackTopic(_index: number, topic: TopicListItem): string {
    return topic.slug;
  }
}
