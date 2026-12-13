import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideZonelessChangeDetection, signal } from '@angular/core';
import { ActivatedRoute, convertToParamMap, ParamMap, Router } from '@angular/router';
import { provideRouter } from '@angular/router';
import { TranslateModule } from '@ngx-translate/core';
import { Subject, of, throwError } from 'rxjs';

import { ModuleDetailComponent } from './module-detail';
import { ModuleService } from '../../../services/request/tutorial/module.service';
import { ProgressService } from '../../../services/request/tutorial/progress.service';
import { AuthService } from '../../../services/request/auth.service';
import { ToastService } from '../../../services/toaster/toast.service';
import { LanguageService } from '../../../services/core/language';
import {
  LessonListItem,
  ModuleDetail,
} from '../../../models/tutorial/tutorial.model';
import { LessonProgressState } from '../../../models/tutorial/progress.model';
import {
  lessonGateState,
  publishedSequence,
  resumeLesson,
  unlockedLessonIds,
} from '../../../services/utils/lesson-gating';

// --- Fixtures ---------------------------------------------------------------

function lesson(over: Partial<LessonListItem> = {}): LessonListItem {
  return {
    id: 1,
    slug: 'l-1',
    title: 'Lesson 1',
    summary: 'Sum',
    order: 0,
    status: 'published',
    readingMinutes: 5,
    difficulty: 1,
    language: 'en',
    ...over,
  };
}

function moduleDetail(lessons: LessonListItem[], over: Partial<ModuleDetail> = {}): ModuleDetail {
  return {
    id: 10,
    slug: 'mod-1',
    title: 'Module One',
    summary: 'Module summary',
    order: 1,
    language: 'en',
    status: 'published',
    author: { id: 1, slug: 'author', username: 'Author' },
    createdAt: '2026-01-01T00:00:00Z',
    updatedAt: '2026-02-01T00:00:00Z',
    lessons,
    ...over,
  };
}

function progress(entries: Array<[number, LessonProgressState]>): ReadonlyMap<number, LessonProgressState> {
  return new Map(entries);
}

// --- Util tests (logique de gating factorisee) -----------------------------

describe('lesson-gating util', () => {
  const seq = [
    lesson({ id: 1, slug: 'a' }),
    lesson({ id: 2, slug: 'b' }),
    lesson({ id: 3, slug: 'c' }),
  ];

  it('publishedSequence ne garde que les mini-cours publies, dans l ordre', () => {
    const mixed = [
      lesson({ id: 1, status: 'published' }),
      lesson({ id: 2, status: 'draft' }),
      lesson({ id: 3, status: 'published' }),
    ];
    expect(publishedSequence(mixed).map((l) => l.id)).toEqual([1, 3]);
  });

  it('unlockedLessonIds : seul le premier est ouvert sans progression', () => {
    const unlocked = unlockedLessonIds(seq, progress([]));
    expect(unlocked.has(1)).toBeTrue();
    expect(unlocked.has(2)).toBeFalse();
    expect(unlocked.has(3)).toBeFalse();
  });

  it('unlockedLessonIds : un done ouvre le suivant (gating en cascade)', () => {
    const unlocked = unlockedLessonIds(seq, progress([[1, 'done']]));
    expect(unlocked.has(2)).toBeTrue();
    expect(unlocked.has(3)).toBeFalse();
  });

  it('resumeLesson : premier non termine, null si tout est fait', () => {
    expect(resumeLesson(seq, progress([[1, 'done']]))?.id).toBe(2);
    expect(resumeLesson(seq, progress([[1, 'done'], [2, 'done'], [3, 'done']]))).toBeNull();
  });

  it('lessonGateState : done / current / available / locked', () => {
    const map = progress([[1, 'done']]);
    const unlocked = unlockedLessonIds(seq, map);
    const current = resumeLesson(seq, map)?.id ?? null;
    expect(lessonGateState(seq[0], map, unlocked, current)).toBe('done');
    expect(lessonGateState(seq[1], map, unlocked, current)).toBe('current');
    expect(lessonGateState(seq[2], map, unlocked, current)).toBe('locked');
  });
});

// --- Component tests --------------------------------------------------------

describe('ModuleDetailComponent', () => {
  let fixture: ComponentFixture<ModuleDetailComponent>;
  let component: ModuleDetailComponent;

  let paramMap$: Subject<ParamMap>;
  let getBySlug: jasmine.Spy;
  let getProgress: jasmine.Spy;
  let duplicateModule: jasmine.Spy;
  let progressSignal: ReturnType<typeof signal<ReadonlyMap<number, LessonProgressState>>>;
  let isModdeur: ReturnType<typeof signal<boolean>>;
  let isLogged: ReturnType<typeof signal<boolean>>;
  let navigate: jasmine.Spy;

  beforeEach(async () => {
    paramMap$ = new Subject<ParamMap>();
    progressSignal = signal<ReadonlyMap<number, LessonProgressState>>(new Map());
    isModdeur = signal(false);
    isLogged = signal(false);

    getBySlug = jasmine.createSpy('getBySlug');
    getProgress = jasmine.createSpy('getProgress').and.returnValue(of([]));
    duplicateModule = jasmine.createSpy('duplicateModule').and.returnValue(of({ data: 'mod-1-copy', message: 'ok' }));

    await TestBed.configureTestingModule({
      imports: [ModuleDetailComponent, TranslateModule.forRoot()],
      providers: [
        provideZonelessChangeDetection(),
        provideRouter([]),
        { provide: ActivatedRoute, useValue: { paramMap: paramMap$.asObservable() } },
        { provide: ModuleService, useValue: { getBySlug, duplicateModule } },
        {
          provide: ProgressService,
          useValue: { progress: progressSignal, getProgress, reset: () => progressSignal.set(new Map()) },
        },
        {
          provide: AuthService,
          useValue: { isModdeurSignal: () => isModdeur(), isLoggedSignal: () => isLogged(), isReadySignal: () => true },
        },
        {
          provide: ToastService,
          useValue: { error: jasmine.createSpy('error'), success: jasmine.createSpy('success') },
        },
        { provide: LanguageService, useValue: { current: () => 'en' } },
      ],
    }).compileComponents();

    navigate = spyOn(TestBed.inject(Router), 'navigate').and.resolveTo(true);

    fixture = TestBed.createComponent(ModuleDetailComponent);
    component = fixture.componentInstance;
  });

  /** Emet un slug et resout getBySlug avec le module fourni. */
  async function loadModule(module: ModuleDetail): Promise<void> {
    getBySlug.and.returnValue(of(module));
    fixture.detectChanges(); // ngOnInit -> souscription paramMap
    paramMap$.next(convertToParamMap({ slug: module.slug }));
    await fixture.whenStable();
    fixture.detectChanges();
  }

  it('cree le composant', () => {
    expect(component).toBeTruthy();
  });

  it('charge le module, calcule les stats agregees (minutes, difficulte max)', async () => {
    const m = moduleDetail([
      lesson({ id: 1, slug: 'a', readingMinutes: 5, difficulty: 1 }),
      lesson({ id: 2, slug: 'b', readingMinutes: 10, difficulty: 3 }),
      lesson({ id: 3, slug: 'c', status: 'draft', readingMinutes: 99, difficulty: 3 }),
    ]);
    await loadModule(m);

    const stats = component['stats']();
    expect(stats.total).toBe(2); // le brouillon est exclu
    expect(stats.minutes).toBe(15);
    expect(stats.difficulty).toBe(3);
    expect(stats.pct).toBe(0);
  });

  it('reflete la progression : %, reprise et etats de gating', async () => {
    const m = moduleDetail([
      lesson({ id: 1, slug: 'a' }),
      lesson({ id: 2, slug: 'b' }),
      lesson({ id: 3, slug: 'c' }),
    ]);
    isLogged.set(true);
    await loadModule(m);

    progressSignal.set(progress([[1, 'done']]));
    fixture.detectChanges();

    expect(component['stats']().pct).toBe(33);
    expect(component['resume']()?.id).toBe(2);
    expect(component['stateOf'](m.lessons[0])).toBe('done');
    expect(component['stateOf'](m.lessons[1])).toBe('current');
    expect(component['stateOf'](m.lessons[2])).toBe('locked');
  });

  it('isEmpty est vrai pour un module sans mini-cours publie', async () => {
    await loadModule(moduleDetail([lesson({ id: 1, status: 'draft' })]));
    expect(component['isEmpty']()).toBeTrue();
  });

  it('liste les brouillons hors parcours, ouvrables et editables, avec leur badge', async () => {
    await loadModule(moduleDetail([
      lesson({ id: 1, slug: 'a' }),
      lesson({ id: 2, slug: 'wip', status: 'draft' }),
    ]));
    const el = fixture.nativeElement as HTMLElement;

    expect(component['stats']().total).toBe(1); // parcours gate inchange
    const rows = el.querySelectorAll<HTMLElement>('.md-drafts .md-row');
    expect(rows.length).toBe(1);
    expect(rows[0].querySelector('.cb-draft')?.textContent?.trim()).toBe('tutorial.module.status.draft');
    expect(rows[0].querySelector('a.md-draft-open')?.getAttribute('href')).toMatch(/\/tutorial\/lecon\/wip$/);
    expect(rows[0].querySelector('a.md-draft-edit')?.getAttribute('href')).toMatch(/\/tutorial\/lecon\/wip\/edit$/);
  });

  it('module brouillon sans mini-cours publie : etat vide + brouillons accessibles + badge en-tete', async () => {
    await loadModule(moduleDetail([lesson({ id: 1, slug: 'wip', status: 'draft' })], { status: 'draft' }));
    const el = fixture.nativeElement as HTMLElement;

    expect(component['isEmpty']()).toBeTrue();
    expect(el.querySelector('.md-status.cb-draft')?.textContent?.trim()).toBe('tutorial.module.status.draft');
    expect(el.querySelector('.md-drafts a.md-draft-open')).not.toBeNull();
  });

  it('recharge avec les brouillons quand le role MODDER+ se confirme apres hydratation', async () => {
    await loadModule(moduleDetail([lesson()]));
    expect(getBySlug).toHaveBeenCalledOnceWith('mod-1', false);

    getBySlug.and.returnValue(of(moduleDetail([lesson(), lesson({ id: 2, slug: 'wip', status: 'draft' })])));
    isModdeur.set(true);
    await fixture.whenStable();
    fixture.detectChanges();

    expect(getBySlug).toHaveBeenCalledTimes(2);
    expect(getBySlug.calls.mostRecent().args).toEqual(['mod-1', true]);
    expect(component['drafts']().map((l) => l.slug)).toEqual(['wip']);

    // Plus de rechargement une fois les brouillons demandes.
    await fixture.whenStable();
    expect(getBySlug).toHaveBeenCalledTimes(2);
  });

  it('membre connecte apres hydratation : recharge pour sa progression, sans brouillons', async () => {
    await loadModule(moduleDetail([lesson()]));
    expect(getProgress).not.toHaveBeenCalled();

    isLogged.set(true);
    await fixture.whenStable();
    fixture.detectChanges();

    expect(getBySlug).toHaveBeenCalledTimes(2);
    expect(getBySlug.calls.mostRecent().args).toEqual(['mod-1', false]);
    expect(getProgress).toHaveBeenCalledWith('mod-1');
  });

  it('sans brouillon : ni section brouillons ni badge de statut', async () => {
    await loadModule(moduleDetail([lesson()]));
    const el = fixture.nativeElement as HTMLElement;
    expect(el.querySelector('.md-drafts')).toBeNull();
    expect(el.querySelector('.md-status')).toBeNull();
  });

  it('charge la progression du module pour un utilisateur connecte', async () => {
    isLogged.set(true);
    await loadModule(moduleDetail([lesson()]));
    expect(getProgress).toHaveBeenCalledWith('mod-1');
  });

  it('positionne notFound sur une 404', async () => {
    getBySlug.and.returnValue(throwError(() => ({ status: 404 })));
    fixture.detectChanges();
    paramMap$.next(convertToParamMap({ slug: 'missing' }));
    await fixture.whenStable();
    fixture.detectChanges();

    expect(component['notFound']()).toBeTrue();
    expect(component['hasError']()).toBeFalse();
  });

  it('positionne hasError sur une erreur non-404', async () => {
    getBySlug.and.returnValue(throwError(() => ({ status: 500, error: { message: 'boom' } })));
    fixture.detectChanges();
    paramMap$.next(convertToParamMap({ slug: 'mod-1' }));
    await fixture.whenStable();
    fixture.detectChanges();

    expect(component['hasError']()).toBeTrue();
    expect(component['notFound']()).toBeFalse();
  });

  it('404 : pas de console.error (état attendu), notFound posé', async () => {
    const errorSpy = spyOn(console, 'error');
    getBySlug.and.returnValue(throwError(() => ({ status: 404 })));
    fixture.detectChanges();
    paramMap$.next(convertToParamMap({ slug: 'missing' }));
    await fixture.whenStable();

    expect(component['notFound']()).toBeTrue();
    expect(errorSpy).not.toHaveBeenCalled();
  });

  it('500 : console.error appelé', async () => {
    const errorSpy = spyOn(console, 'error');
    getBySlug.and.returnValue(throwError(() => ({ status: 500 })));
    fixture.detectChanges();
    paramMap$.next(convertToParamMap({ slug: 'mod-1' }));
    await fixture.whenStable();

    expect(errorSpy).toHaveBeenCalled();
  });

  it('duplicate (MODDER+) duplique puis navigue vers l édition de la copie', async () => {
    isModdeur.set(true);
    await loadModule(moduleDetail([lesson()]));
    await component['duplicate']();
    expect(duplicateModule).toHaveBeenCalledWith(10);
    expect(navigate).toHaveBeenCalledWith(['/', 'en', 'tutorial', 'module', 'mod-1-copy', 'edit']);
  });

  it('duplicate inerte si non modder', async () => {
    isModdeur.set(false);
    await loadModule(moduleDetail([lesson()]));
    await component['duplicate']();
    expect(duplicateModule).not.toHaveBeenCalled();
  });

  it('toggleSide bascule l etat de la sidebar repliable', () => {
    expect(component['sideOpen']()).toBeFalse();
    component['toggleSide']();
    expect(component['sideOpen']()).toBeTrue();
  });
});
