import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, Router, convertToParamMap } from '@angular/router';
import { of, throwError } from 'rxjs';

import { DiscoveryComponent } from './discovery';
import { SearchService } from '../../../services/request/search/search.service';
import { TopicService } from '../../../services/request/forum/topic.service';
import { LanguageService } from '../../../services/core/language';
import { commonTestProviders } from '../../../../testing/test-setup';
import { LessonSearchItem, SearchResult } from '../../../models/search/search.model';
import { TopicListItem } from '../../../models/forum/forum.model';
import { PagedResult } from '../../../models/interface/paged';

describe('DiscoveryComponent (logic)', () => {
  let searchService: jasmine.SpyObj<SearchService>;
  let topicService: jasmine.SpyObj<TopicService>;
  let router: jasmine.SpyObj<Router>;
  let queryParams: Record<string, string> = {};

  beforeEach(() => { queryParams = {}; });

  function build(): DiscoveryComponent {
    searchService = jasmine.createSpyObj<SearchService>('SearchService', ['search']);
    searchService.search.and.returnValue(of({
      lessons: [{ slug: 'l1' } as LessonSearchItem],
      topics: [{ slug: 't1' } as unknown as TopicListItem],
      tags: [{ tag: 'a', count: 10 }, { tag: 'b', count: 2 }],
    } as SearchResult));

    topicService = jasmine.createSpyObj<TopicService>('TopicService', ['list']);
    topicService.list.and.returnValue(of({ items: [{ slug: 'hot1' } as unknown as TopicListItem], total: 1 } as unknown as PagedResult<TopicListItem>));

    router = jasmine.createSpyObj<Router>('Router', ['navigate']);
    router.navigate.and.resolveTo(true);

    TestBed.configureTestingModule({
      imports: [DiscoveryComponent],
      providers: [
        ...commonTestProviders(),
        { provide: SearchService, useValue: searchService },
        { provide: TopicService, useValue: topicService },
        { provide: LanguageService, useValue: { current: () => 'en' } },
        { provide: Router, useValue: router },
        { provide: ActivatedRoute, useValue: { snapshot: { queryParamMap: convertToParamMap(queryParams) } } },
      ],
    });

    return TestBed.createComponent(DiscoveryComponent).componentInstance;
  }

  afterEach(() => TestBed.resetTestingModule());

  // ===== init =====

  it('init avec requête vide charge hot topics et tags', async () => {
    const c = build();
    await c.ngOnInit();
    expect(searchService.search).toHaveBeenCalledWith('', 'all', 'en', 20);
    expect(topicService.list).toHaveBeenCalled();
    expect(c.hotTopics().length).toBe(1);
    expect(c.tags().length).toBe(2);
  });

  it('init avec requête ne charge pas les hot topics', async () => {
    queryParams = { q: 'fusion', scope: 'forum' };
    const c = build();
    await c.ngOnInit();
    expect(c.query()).toBe('fusion');
    expect(c.scope()).toBe('forum');
    expect(topicService.list).not.toHaveBeenCalled();
    expect(c.hotTopics()).toEqual([]);
  });

  it('runSearch gère l erreur', async () => {
    const c = build();
    searchService.search.and.returnValue(throwError(() => ({})));
    await c.ngOnInit();
    expect(c.hasError()).toBeTrue();
    expect(c.loading()).toBeFalse();
  });

  // ===== computed =====

  it('hasQuery / showLessons / showTopics / isEmptyResult', async () => {
    const c = build();
    await c.ngOnInit();
    c.query.set('q');
    expect(c.hasQuery()).toBeTrue();
    expect(c.showLessons()).toBeTrue();
    expect(c.showTopics()).toBeTrue();
    c.scope.set('forum');
    expect(c.showLessons()).toBeFalse();
    c.scope.set('tutorial');
    expect(c.showTopics()).toBeFalse();

    c.scope.set('all');
    c.lessons.set([]);
    c.topics.set([]);
    c.loading.set(false);
    c.hasError.set(false);
    expect(c.isEmptyResult()).toBeTrue();
  });

  it('askParams pré-remplit avec la requête', () => {
    const c = build();
    c.query.set('  hello ');
    expect(c.askParams()).toEqual({ title: 'hello' });
    c.query.set('');
    expect(c.askParams()).toEqual({});
  });

  // ===== bucketize =====

  it('bucketize répartit en paliers 1..4', () => {
    const c = build();
    const out = c['bucketize']([
      { tag: 'big', count: 100 },
      { tag: 'mid', count: 60 },
      { tag: 'small', count: 30 },
      { tag: 'tiny', count: 5 },
    ]);
    expect(out.map((t) => t.bucket)).toEqual([4, 3, 2, 1]);
    expect(c['bucketize']([])).toEqual([]);
    expect(c['bucketize']([{ tag: 'z', count: 0 }])[0].bucket).toBe(1);
  });

  // ===== interactions =====

  it('onInput débounce la recherche', async () => {
    const c = build();
    await c.ngOnInit();
    jasmine.clock().install();
    searchService.search.calls.reset();
    c.onInput({ target: { value: 'abc' } } as unknown as Event);
    expect(c.query()).toBe('abc');
    expect(searchService.search).not.toHaveBeenCalled();
    jasmine.clock().tick(250);
    jasmine.clock().uninstall();
    await Promise.resolve();
    expect(searchService.search).toHaveBeenCalled();
  });

  it('clearQuery efface et relance', async () => {
    const c = build();
    c.query.set('abc');
    searchService.search.calls.reset();
    c.clearQuery();
    expect(c.query()).toBe('');
    await Promise.resolve();
    expect(searchService.search).toHaveBeenCalled();
  });

  it('setScope relance (no-op si inchangé)', async () => {
    const c = build();
    searchService.search.calls.reset();
    c.setScope('all');
    expect(searchService.search).not.toHaveBeenCalled();
    c.setScope('forum');
    expect(c.scope()).toBe('forum');
    await Promise.resolve();
    expect(searchService.search).toHaveBeenCalled();
  });

  it('selectTag remplit la requête et relance', async () => {
    const c = build();
    searchService.search.calls.reset();
    c.selectTag('bepinex');
    expect(c.query()).toBe('bepinex');
    await Promise.resolve();
    expect(searchService.search).toHaveBeenCalled();
  });

  it('retry relance la recherche', async () => {
    const c = build();
    searchService.search.calls.reset();
    c.retry();
    await Promise.resolve();
    expect(searchService.search).toHaveBeenCalled();
  });

  // ===== url sync =====

  it('syncUrl normalise les paramètres (null pour valeurs par défaut)', async () => {
    const c = build();
    await c.ngOnInit();
    router.navigate.calls.reset();
    c.query.set('q');
    c.scope.set('forum');
    c['syncUrl']();
    const opts = router.navigate.calls.mostRecent().args[1]!;
    expect(opts.queryParams).toEqual({ q: 'q', scope: 'forum' });

    c.query.set('');
    c.scope.set('all');
    c['syncUrl']();
    const opts2 = router.navigate.calls.mostRecent().args[1]!;
    expect(opts2.queryParams).toEqual({ q: null, scope: null });
  });

  // ===== track =====

  it('trackTag / trackLesson / trackTopic', () => {
    const c = build();
    expect(c.trackTag(0, { tag: 'x', count: 1, bucket: 1 })).toBe('x');
    expect(c.trackLesson(0, { slug: 'l' } as LessonSearchItem)).toBe('l');
    expect(c.trackTopic(0, { slug: 't' } as unknown as TopicListItem)).toBe('t');
  });

  it('normalizeScope', () => {
    const c = build();
    expect(c['normalizeScope']('tutorial')).toBe('tutorial');
    expect(c['normalizeScope']('forum')).toBe('forum');
    expect(c['normalizeScope']('garbage')).toBe('all');
    expect(c['normalizeScope'](null)).toBe('all');
  });
});
