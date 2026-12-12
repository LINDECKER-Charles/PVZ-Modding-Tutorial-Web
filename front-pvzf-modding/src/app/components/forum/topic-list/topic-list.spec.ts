import { TestBed } from '@angular/core/testing';
import { RESPONSE_INIT, signal } from '@angular/core';
import { ActivatedRoute, convertToParamMap, Router } from '@angular/router';
import { of, throwError } from 'rxjs';

import { TopicListComponent } from './topic-list';
import { TopicService } from '../../../services/request/forum/topic.service';
import { PagedResult } from '../../../models/interface/paged';
import { ForumCategoryService } from '../../../services/request/forum/forum-category.service';
import { AuthService } from '../../../services/request/auth.service';
import { LanguageService } from '../../../services/core/language';
import { ToastService } from '../../../services/toaster/toast.service';
import { activatedRouteStub, commonTestProviders } from '../../../../testing/test-setup';
import { MetaService } from '../../../services/meta/meta.service';
import { TopicListItem } from '../../../models/forum/forum.model';

function makeItem(over: Partial<TopicListItem> = {}): TopicListItem {
  return {
    id: 1, slug: 's', title: 'T', type: 'question', excerpt: '',
    author: { id: 1, slug: 'a', username: 'A', role: 'USER' } as unknown as TopicListItem['author'],
    tags: [], commentCount: 0, reactionCount: 0,
    isPinned: false, isLocked: false, isResolved: false,
    createdAt: '2026-01-01T00:00:00Z', language: 'en', score: 0,
    ...over,
  };
}

describe('TopicListComponent (logic)', () => {
  let topicService: jasmine.SpyObj<TopicService>;
  let toaster: jasmine.SpyObj<ToastService>;
  let langSig: ReturnType<typeof signal<string>>;
  let logged: ReturnType<typeof signal<boolean>>;
  let frozen: ReturnType<typeof signal<boolean>>;
  let fixture: import('@angular/core/testing').ComponentFixture<TopicListComponent>;
  let responseInit: ResponseInit;

  /** `query` : paramètres d'URL de la page (`?page=N`). */
  function build(query: Record<string, string> = {}): TopicListComponent {
    const queryParamMap = convertToParamMap(query);
    responseInit = { status: 200 };
    topicService = jasmine.createSpyObj<TopicService>('TopicService', ['list', 'listMyDrafts']);
    topicService.list.and.returnValue(of({ items: [makeItem()], total: 1 } as unknown as PagedResult<TopicListItem>));
    topicService.listMyDrafts.and.returnValue(of({ items: [], total: 2 } as unknown as PagedResult<TopicListItem>));

    toaster = jasmine.createSpyObj<ToastService>('ToastService', ['error']);
    langSig = signal('en');
    logged = signal(true);
    frozen = signal(false);

    TestBed.configureTestingModule({
      imports: [TopicListComponent],
      providers: [
        ...commonTestProviders(),
        { provide: TopicService, useValue: topicService },
        { provide: ForumCategoryService, useValue: { list: () => of([{ id: 1, slug: 'c', name: 'C', order: 0 }]) } },
        {
          provide: AuthService,
          useValue: {
            isLoggedSignal: logged,
            isFrozenSignal: frozen,
          },
        },
        {
          provide: LanguageService,
          useValue: { current: langSig, languages: () => [], detectedLang: () => langSig() },
        },
        { provide: ToastService, useValue: toaster },
        {
          provide: ActivatedRoute,
          useValue: {
            ...activatedRouteStub,
            snapshot: { ...activatedRouteStub.snapshot, queryParamMap },
            queryParamMap: of(queryParamMap),
          },
        },
        { provide: RESPONSE_INIT, useValue: responseInit },
      ],
    });

    fixture = TestBed.createComponent(TopicListComponent);
    return fixture.componentInstance;
  }

  beforeEach(() => {
    try { localStorage.removeItem('pvzf.filters.forum'); } catch { /* noop */ }
  });

  afterEach(() => TestBed.resetTestingModule());

  // ===== init =====

  it('ngOnInit charge catégories, topics et compteur de brouillons', async () => {
    const c = build();
    await c.ngOnInit();
    expect(c.categories().length).toBe(1);
    expect(c.topics().length).toBe(1);
    expect(c.total()).toBe(1);
    expect(c.draftsCount()).toBe(2);
    expect(c.languageFilter()).toBe('en'); // défaut = langue détectée (figée)
  });

  it('utilise le filtre langue persisté au démarrage', async () => {
    localStorage.setItem('pvzf.filters.forum', JSON.stringify({ lang: 'fr' }));
    const c = build();
    await c.ngOnInit();
    expect(c.languageFilter()).toBe('fr');
  });

  it('compteur de brouillons à -1 pour un anonyme', async () => {
    const c = build();
    logged.set(false);
    await c.ngOnInit();
    expect(c.draftsCount()).toBe(-1);
  });

  // ===== query construite =====

  it('loadTopics construit la requête (allLanguages quand filtre=all)', async () => {
    const c = build();
    c.languageFilter.set(TopicListComponent.ALL_LANGUAGES);
    await c.loadTopics();
    const q = topicService.list.calls.mostRecent().args[0];
    expect(q.type).toBe('question');
    expect(q.sort).toBe('Recent');
    expect(q.allLanguages).toBeTrue();
    expect(q.language).toBeUndefined();
  });

  it('loadTopics filtre par langue quand un code est choisi', async () => {
    const c = build();
    c.languageFilter.set('fr');
    await c.loadTopics();
    const q = topicService.list.calls.mostRecent().args[0];
    expect(q.allLanguages).toBeUndefined();
    expect(q.language).toBe('fr');
  });

  it('loadTopics en vue brouillons porte mine + status draft et alimente le compteur', async () => {
    const c = build();
    c.activeTab.set('drafts');
    topicService.list.and.returnValue(of({ items: [makeItem()], total: 5 } as unknown as PagedResult<TopicListItem>));
    await c.loadTopics();
    const q = topicService.list.calls.mostRecent().args[0];
    expect(q.mine).toBeTrue();
    expect(q.status).toBe('draft');
    expect(c.draftsCount()).toBe(5);
  });

  it('loadTopics gère l erreur', async () => {
    const c = build();
    topicService.list.and.returnValue(throwError(() => ({ error: { message: 'boom' } })));
    await c.loadTopics();
    expect(c.hasError()).toBeTrue();
    expect(toaster.error).toHaveBeenCalledWith('boom');
    expect(c.loading()).toBeFalse();
    // Rendu serveur : 503 plutôt qu'une liste vide indexée.
    expect(responseInit.status).toBe(503);
  });

  // ===== computed =====

  it('computeds de pagination', () => {
    const c = build();
    c.limit.set(20);
    c.total.set(45);
    c.offset.set(20);
    expect(c.currentPage()).toBe(2);
    expect(c.pageCount()).toBe(3);
    expect(c.canPrev()).toBeTrue();
    expect(c.canNext()).toBeTrue();
    expect(c.rangeStart()).toBe(21);
    expect(c.rangeEnd()).toBe(40);
    c.total.set(0);
    expect(c.rangeStart()).toBe(0);
  });

  it('hasActiveFilters détecte tout filtre restrictif', () => {
    const c = build();
    c.languageFilter.set(TopicListComponent.ALL_LANGUAGES);
    expect(c.hasActiveFilters()).toBeFalse();
    c.search.set('q');
    expect(c.hasActiveFilters()).toBeTrue();
    c.search.set('');
    c.tag.set('x');
    expect(c.hasActiveFilters()).toBeTrue();
  });

  it('canCreate exige connecté et non gelé', () => {
    const c = build();
    expect(c.canCreate()).toBeTrue();
    frozen.set(true);
    expect(c.canCreate()).toBeFalse();
    frozen.set(false);
    logged.set(false);
    expect(c.canCreate()).toBeFalse();
  });

  it('draftsBadge n affiche que les comptes positifs', () => {
    const c = build();
    c.draftsCount.set(-1);
    expect(c.draftsBadge()).toBeNull();
    c.draftsCount.set(0);
    expect(c.draftsBadge()).toBeNull();
    c.draftsCount.set(3);
    expect(c.draftsBadge()).toBe(3);
  });

  it('isPrimarySort distingue tri segment et menu', () => {
    const c = build();
    expect(c.isPrimarySort()).toBeTrue();
    c.sort.set('Unanswered');
    expect(c.isPrimarySort()).toBeTrue();
  });

  // ===== filtres =====

  it('setSort recharge depuis le début (no-op si inchangé)', async () => {
    const c = build();
    topicService.list.calls.reset();
    await c.setSort('Recent');
    expect(topicService.list).not.toHaveBeenCalled();
    await c.setSort('Top');
    expect(c.sort()).toBe('Top');
    expect(c.offset()).toBe(0);
    expect(topicService.list).toHaveBeenCalled();
  });

  it('onCategoryChange applique la catégorie et recharge', async () => {
    const c = build();
    c.onCategoryChange({ target: { value: 'cat' } } as unknown as Event);
    expect(c.category()).toBe('cat');
    c.onCategoryChange({ target: { value: '' } } as unknown as Event);
    expect(c.category()).toBeUndefined();
  });

  it('selectTag / clearTag', async () => {
    const c = build();
    c.selectTag('bep');
    expect(c.tag()).toBe('bep');
    c.clearTag();
    expect(c.tag()).toBeUndefined();
  });

  it('setHideResolved bascule (no-op si inchangé) et persiste', async () => {
    const c = build();
    topicService.list.calls.reset();
    await c.setHideResolved(false);
    expect(topicService.list).not.toHaveBeenCalled();
    await c.setHideResolved(true);
    expect(c.hideResolved()).toBeTrue();
    expect(JSON.parse(localStorage.getItem('pvzf.filters.forum')!).hideResolved).toBeTrue();
  });

  it('restorePrefs restaure hideResolved depuis le stockage', async () => {
    localStorage.setItem('pvzf.filters.forum', JSON.stringify({ hideResolved: true }));
    const c = build();
    await c.ngOnInit();
    expect(c.hideResolved()).toBeTrue();
  });

  it('changeLanguageFilter via onLanguageFilterChange persiste et recharge', async () => {
    const c = build();
    c.onLanguageFilterChange({ target: { value: 'fr' } } as unknown as Event);
    await Promise.resolve();
    expect(c.languageFilter()).toBe('fr');
    expect(JSON.parse(localStorage.getItem('pvzf.filters.forum')!).lang).toBe('fr');
  });

  it('showDrafts ignoré pour un anonyme', async () => {
    const c = build();
    logged.set(false);
    await c.showDrafts();
    expect(c.activeTab()).toBe('questions');
    expect(c.isDraftsTab()).toBeFalse();
  });

  it('selectTab bascule onglet, réinitialise la pagination et persiste le statut', async () => {
    const c = build();
    c.offset.set(40);
    await c.showDrafts();
    expect(c.activeTab()).toBe('drafts');
    expect(c.isDraftsTab()).toBeTrue();
    expect(c.offset()).toBe(0);
    expect(JSON.parse(localStorage.getItem('pvzf.filters.forum')!).status).toBe('drafts');
    await c.showQuestions();
    expect(c.activeTab()).toBe('questions');
    expect(JSON.parse(localStorage.getItem('pvzf.filters.forum')!).status).toBe('questions');
  });

  it('selectTab no-op si onglet déjà actif', async () => {
    const c = build();
    topicService.list.calls.reset();
    await c.showQuestions();
    expect(topicService.list).not.toHaveBeenCalled();
  });

  it('restorePrefs restaure drafts seulement si connecté', async () => {
    localStorage.setItem('pvzf.filters.forum', JSON.stringify({ status: 'drafts' }));
    const c = build();
    await c.ngOnInit();
    expect(c.activeTab()).toBe('drafts');
  });

  it('restorePrefs retombe sur questions pour un anonyme même si drafts persisté', async () => {
    localStorage.setItem('pvzf.filters.forum', JSON.stringify({ status: 'drafts' }));
    const c = build();
    logged.set(false);
    await c.ngOnInit();
    expect(c.activeTab()).toBe('questions');
  });

  // ===== pagination actions =====

  it('nextPage / prevPage / goToPage déplacent l offset', async () => {
    const c = build();
    c.limit.set(20);
    c.total.set(60);
    await c.nextPage();
    expect(c.offset()).toBe(20);
    await c.prevPage();
    expect(c.offset()).toBe(0);
    await c.goToPage(3);
    expect(c.offset()).toBe(40);
    // page courante : no-op
    topicService.list.calls.reset();
    await c.goToPage(3);
    expect(topicService.list).not.toHaveBeenCalled();
  });

  it('goToPage reflète la page dans l URL (paramètre retiré en page 1)', async () => {
    const c = build({ page: '2' });
    const navigate = spyOn(TestBed.inject(Router), 'navigate').and.resolveTo(true);
    topicService.list.and.returnValue(of({ items: [makeItem()], total: 60 } as unknown as PagedResult<TopicListItem>));
    await c.ngOnInit();

    await c.goToPage(3);
    expect(navigate.calls.mostRecent().args[1]?.queryParams).toEqual({ page: 3 });
    await c.goToPage(1);
    expect(navigate.calls.mostRecent().args[1]?.queryParams).toEqual({ page: null });
  });

  // ===== pagination crawlable (?page=N) =====

  it('ngOnInit lit la page dans l URL (rendu serveur d une page 2+)', async () => {
    const c = build({ page: '3' });
    await c.ngOnInit();
    expect(c.offset()).toBe(40);
    expect(topicService.list.calls.mostRecent().args[0]).toEqual(jasmine.objectContaining({ offset: 40 }));
  });

  it('paramètre page invalide => première page', async () => {
    const c = build({ page: 'abc' });
    await c.ngOnInit();
    expect(c.offset()).toBe(0);
  });

  it('page 2+ : canonical auto-référent avec ?page=N et sans hreflang', async () => {
    const c = build({ page: '2' });
    const meta = TestBed.inject(MetaService);
    const canonical = spyOn(meta, 'updateCanonical');
    const alternates = spyOn(meta, 'updateAlternates');
    topicService.list.and.returnValue(of({ items: [makeItem()], total: 30 } as unknown as PagedResult<TopicListItem>));

    await c.ngOnInit();

    expect(canonical).toHaveBeenCalledWith(jasmine.stringMatching(/\/en\/forum\?page=2$/));
    expect(alternates).toHaveBeenCalledWith([]);
    expect(responseInit.status).toBe(200);
  });

  it('page hors plage (aucun sujet) : 404 + noindex, pas de liste vide indexée', async () => {
    const c = build({ page: '9' });
    const robots = spyOn(TestBed.inject(MetaService), 'updateRobots');
    topicService.list.and.returnValue(of({ items: [], total: 30 } as unknown as PagedResult<TopicListItem>));

    await c.ngOnInit();

    expect(responseInit.status).toBe(404);
    expect(robots).toHaveBeenCalledWith('noindex, nofollow');
  });

  it('nextPage no-op en fin de liste', async () => {
    const c = build();
    c.limit.set(20);
    c.total.set(10);
    topicService.list.calls.reset();
    await c.nextPage();
    expect(topicService.list).not.toHaveBeenCalled();
  });

  // ===== recherche débouncée =====

  it('onSearchInput débounce avant de recharger', async () => {
    const c = build();
    jasmine.clock().install();
    topicService.list.calls.reset();
    c.onSearchInput({ target: { value: 'fusion' } } as unknown as Event);
    expect(c.search()).toBe('fusion');
    expect(topicService.list).not.toHaveBeenCalled();
    jasmine.clock().tick(300);
    jasmine.clock().uninstall();
    await Promise.resolve();
    expect(topicService.list).toHaveBeenCalled();
  });

  it('clearSearch efface et recharge si un terme était actif', async () => {
    const c = build();
    c.search.set('fusion');
    topicService.list.calls.reset();
    c.clearSearch();
    expect(c.search()).toBe('');
    await Promise.resolve();
    expect(topicService.list).toHaveBeenCalled();
  });

  it('trackBySlug renvoie le slug', () => {
    const c = build();
    expect(c.trackBySlug(0, makeItem({ slug: 'abc' }))).toBe('abc');
  });

  // ===== découplage interface / filtrage (PP-G1) =====

  it('un changement de langue d interface ne modifie plus le filtre de contenu', async () => {
    const c = build();
    await c.ngOnInit();
    c.onLanguageFilterChange({ target: { value: 'fr' } } as unknown as Event);
    await Promise.resolve();
    langSig.set('es'); // bascule de l interface : ne doit plus impacter le filtre
    await Promise.resolve();
    expect(c.languageFilter()).toBe('fr'); // filtre figé, découplé de l UI
  });

  it('persiste tri et pagination dans pvzf.filters.forum', async () => {
    const c = build();
    await c.setSort('Top');
    const prefs = JSON.parse(localStorage.getItem('pvzf.filters.forum')!);
    expect(prefs.sort).toBe('Top');
  });
});
