import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { RESPONSE_INIT, signal } from '@angular/core';
import { TranslateModule } from '@ngx-translate/core';
import { of, throwError } from 'rxjs';

import { CurriculumComponent } from './curriculum';
import { ModuleService } from '../../../services/request/tutorial/module.service';
import { LessonService } from '../../../services/request/tutorial/lesson.service';
import { ProgressService } from '../../../services/request/tutorial/progress.service';
import { AuthService } from '../../../services/request/auth.service';
import { ToastService } from '../../../services/toaster/toast.service';
import { LanguageService } from '../../../services/core/language';
import { CdkDragDrop } from '@angular/cdk/drag-drop';
import { LessonListItem, ModuleDetail, ModuleListItem, ServiceResult } from '../../../models/tutorial/tutorial.model';

/** Fabrique un module détail minimal pour les tests de rendu. */
function makeModule(over: Partial<ModuleDetail> = {}): ModuleDetail {
  return {
    id: 1,
    slug: 'getting-started',
    title: 'Getting started',
    summary: 'Intro module',
    order: 0,
    language: 'en',
    status: 'published',
    author: { id: 1, username: 'mod', slug: 'mod', role: 'MODDER' } as unknown as ModuleDetail['author'],
    createdAt: '2026-01-01T00:00:00Z',
    lessons: [
      { id: 10, slug: 'l1', title: 'Lesson 1', order: 0, status: 'published', readingMinutes: 12, difficulty: 2, language: 'en' },
      { id: 11, slug: 'l2', title: 'Lesson 2', order: 1, status: 'published', readingMinutes: 8, difficulty: 1, language: 'en' },
    ],
    ...over,
  };
}

describe('CurriculumComponent', () => {
  let fixture: ComponentFixture<CurriculumComponent>;

  // Signaux pilotables par test.
  const progressSig = signal<ReadonlyMap<number, 'done' | 'in_progress'>>(new Map());
  const isModdeurSig = signal(false);
  const isLoggedSig = signal(false);
  const isReadySig = signal(true);

  let moduleStub: Partial<ModuleService>;

  function configure(modules: ModuleDetail[]): void {
    progressSig.set(new Map());

    moduleStub = {
      listCurriculum: () => of(modules.map((m) => ({ slug: m.slug } as unknown as ModuleListItem))),
      getBySlug: (slug: string) => of(modules.find((m) => m.slug === slug)!),
      reorder: () => of({ success: true } as unknown as ServiceResult),
    };

    TestBed.configureTestingModule({
      imports: [CurriculumComponent, TranslateModule.forRoot()],
      providers: [
        provideRouter([]),
        { provide: RESPONSE_INIT, useValue: { status: 200 } },
        { provide: ModuleService, useValue: moduleStub },
        { provide: LessonService, useValue: { reorder: () => of({ success: true } as unknown as ServiceResult) } },
        {
          provide: ProgressService,
          useValue: {
            progress: progressSig.asReadonly(),
            getProgress: () => of([]),
            reset: () => {},
          },
        },
        {
          provide: AuthService,
          useValue: {
            isModdeurSignal: isModdeurSig.asReadonly(),
            isLoggedSignal: isLoggedSig.asReadonly(),
            isReadySignal: isReadySig.asReadonly(),
          },
        },
        { provide: ToastService, useValue: { success: () => {}, error: () => {} } },
        {
          provide: LanguageService,
          useValue: { current: () => 'en', languages: () => [], detectedLang: () => 'en' },
        },
      ],
    });

    fixture = TestBed.createComponent(CurriculumComponent);
  }

  afterEach(() => {
    isModdeurSig.set(false);
    isLoggedSig.set(false);
    isReadySig.set(true);
    progressSig.set(new Map());
    try { localStorage.removeItem('pvzf.filters.tutorial'); } catch { /* noop */ }
    TestBed.resetTestingModule();
  });

  async function ready(): Promise<HTMLElement> {
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();
    return fixture.nativeElement as HTMLElement;
  }

  it('crée le composant', async () => {
    configure([makeModule()]);
    const el = await ready();
    expect(fixture.componentInstance).toBeTruthy();
    expect(el.querySelector('app-page-head')).not.toBeNull();
  });

  it('rend le hero PageHead avec le kicker (clé i18n)', async () => {
    configure([makeModule()]);
    const el = await ready();
    const head = el.querySelector('app-page-head');
    // Signal inputs n'emettent pas d'attribut ng-reflect-* : on lit le DOM rendu
    // par PageHead (TranslateModule.forRoot sans loader renvoie la cle telle quelle).
    expect(head?.querySelector('.ph-kicker')?.textContent?.trim()).toBe('tutorial.curriculum.kicker');
    expect(head?.querySelector('.ph-title')?.textContent?.trim()).toBe('tutorial.curriculum.title');
  });

  it('factorise le coût en soleils via app-sun-rating (un par leçon avec difficulté)', async () => {
    configure([makeModule()]);
    const el = await ready();
    // 2 leçons (difficulté 2 et 1) + 0 dans le resume (anonyme) => 2 sun-ratings.
    expect(el.querySelectorAll('.lesson-cost').length).toBe(2);
    expect(el.querySelectorAll('app-prog-bar').length).toBe(1);
    // Aucune trace de l'ancien markup soleil maison.
    expect(el.querySelector('.difficulty-sun')).toBeNull();
    expect(el.querySelector('.prog-bar-fill')).toBeNull();
  });

  it('affiche le badge Fused sur les leçons terminées', async () => {
    configure([makeModule()]);
    progressSig.set(new Map([[10, 'done']]));
    const el = await ready();
    expect(el.querySelectorAll('.lesson-fused').length).toBe(1);
  });

  it('verrouille la leçon suivante tant que la précédente n est pas terminée (gating préservé)', async () => {
    configure([makeModule()]);
    const el = await ready();
    // l1 déverrouillé (courant), l2 verrouillé.
    expect(el.querySelectorAll('.lesson-state-locked').length).toBe(1);
    expect(el.querySelector('.lesson-link-locked')).not.toBeNull();
  });

  it('un brouillon reste cliquable (lecture + édition) avec son badge, sans être verrouillé', async () => {
    configure([makeModule({
      lessons: [
        { id: 10, slug: 'l1', title: 'Lesson 1', order: 0, status: 'published', language: 'en' },
        { id: 12, slug: 'wip', title: 'Work in progress', order: 1, status: 'draft', language: 'en' },
        { id: 13, slug: 'old', title: 'Old one', order: 2, status: 'archived', language: 'en' },
      ],
    })]);
    const el = await ready();

    const drafts = Array.from(el.querySelectorAll<HTMLElement>('.lesson-row.lesson-state-draft'));
    expect(drafts.length).toBe(2);
    expect(el.querySelector('.lesson-link-locked')).toBeNull();

    const [wip, old] = drafts;
    expect(wip.querySelector('a.lesson-link')?.getAttribute('href')).toMatch(/\/tutorial\/lecon\/wip$/);
    expect(wip.querySelector('a.lesson-edit')?.getAttribute('href')).toMatch(/\/tutorial\/lecon\/wip\/edit$/);
    expect(wip.querySelector('.cb-draft')?.textContent?.trim()).toBe('tutorial.curriculum.statusDraft');
    expect(old.querySelector('.cb-draft')?.textContent?.trim()).toBe('tutorial.curriculum.statusArchived');
  });

  it('montre la carte reprise enrichie pour un utilisateur connecté', async () => {
    isLoggedSig.set(true);
    configure([makeModule()]);
    const el = await ready();
    const resume = el.querySelector('.resume-card');
    expect(resume).not.toBeNull();
    expect(resume?.querySelector('.resume-meta')).not.toBeNull();
    expect(resume?.querySelector('.resume-meta-suns')).not.toBeNull();
  });

  it('affiche la ligne « + add a mini-course » et les boutons-icônes pour un MODDER', async () => {
    isModdeurSig.set(true);
    configure([makeModule()]);
    const el = await ready();
    expect(el.querySelector('.lesson-add')).not.toBeNull();
    expect(el.querySelectorAll('.module-actions .icon-btn').length).toBe(2);
  });

  it('masque les outils MODDER pour un utilisateur simple', async () => {
    configure([makeModule()]);
    const el = await ready();
    expect(el.querySelector('.lesson-add')).toBeNull();
    expect(el.querySelector('.icon-btn')).toBeNull();
    expect(el.querySelector('.reorder-toggle')).toBeNull();
  });

  it('rend l état vide mascotté quand aucun module', async () => {
    configure([]);
    const el = await ready();
    const empty = el.querySelector('app-empty-state');
    expect(empty).not.toBeNull();
    // Signal input -> pas de ng-reflect-* : on lit le titre rendu par EmptyState.
    expect(empty?.querySelector('.state-title')?.textContent?.trim()).toBe('tutorial.curriculum.emptyTitle');
  });

  // --- Logique : chargement / erreurs / dérivés ------------------------------
  describe('logique interne', () => {
    function instance(): CurriculumComponent {
      return fixture.componentInstance;
    }

    it('hasError + toast quand listCurriculum rejette', async () => {
      configure([makeModule()]);
      const errorSpy = spyOn(TestBed.inject(ToastService), 'error');
      (TestBed.inject(ModuleService) as Partial<ModuleService>).listCurriculum = () =>
        throwError(() => ({ error: { message: 'load-fail' } }));
      await ready();
      expect(instance()['hasError']()).toBeTrue();
      expect(errorSpy).toHaveBeenCalledWith('load-fail');
      expect(instance()['loading']()).toBeFalse();
    });

    it('rendu serveur : cursus non chargé => 503', async () => {
      configure([makeModule()]);
      const init = TestBed.inject(RESPONSE_INIT) as ResponseInit;
      (TestBed.inject(ModuleService) as Partial<ModuleService>).listCurriculum = () =>
        throwError(() => ({ error: { message: 'load-fail' } }));
      await ready();
      expect(init.status).toBe(503);
    });

    it('connecté : charge la progression', async () => {
      isLoggedSig.set(true);
      configure([makeModule()]);
      const getProgress = jasmine.createSpy('getProgress').and.returnValue(of([]));
      (TestBed.inject(ProgressService) as unknown as { getProgress: jasmine.Spy }).getProgress = getProgress;
      await ready();
      expect(getProgress).toHaveBeenCalled();
    });

    it('anonyme : reset de la progression', async () => {
      configure([makeModule()]);
      const reset = jasmine.createSpy('reset');
      (TestBed.inject(ProgressService) as unknown as { reset: jasmine.Spy }).reset = reset;
      await ready();
      expect(reset).toHaveBeenCalled();
    });

    it('percentDone / doneCount / allComplete reflètent la progression', async () => {
      configure([makeModule()]);
      progressSig.set(new Map([[10, 'done'], [11, 'done']]));
      await ready();
      expect(instance()['doneCount']()).toBe(2);
      expect(instance()['percentDone']()).toBe(100);
      expect(instance()['allComplete']()).toBeTrue();
      expect(instance()['resumeLesson']()).toBeNull();
    });

    it('stages : setup atteint à >0%, build à 34%, ship à 67%', async () => {
      configure([makeModule()]);
      progressSig.set(new Map([[10, 'done']])); // 1/2 = 50%
      await ready();
      const stages = instance()['stages']();
      expect(stages.find((s) => s.key === 'setup')!.reached).toBeTrue();
      expect(stages.find((s) => s.key === 'build')!.reached).toBeTrue();
      expect(stages.find((s) => s.key === 'ship')!.reached).toBeFalse();
    });

    it('moduleProgress et lessonState', async () => {
      configure([makeModule()]);
      progressSig.set(new Map([[10, 'done']]));
      await ready();
      const mod = instance()['modules']()[0];
      const prog = instance()['moduleProgress'](mod);
      expect(prog.done).toBe(1);
      expect(prog.total).toBe(2);
      expect(instance()['lessonState'](mod.lessons[0])).toBe('done');
      expect(instance()['lessonState'](mod.lessons[1])).toBe('current'); // déverrouillé car précédent done
    });

    it('difficultyOf borne 1..3 et null', async () => {
      configure([makeModule()]);
      await ready();
      expect(instance()['difficultyOf']({ difficulty: 5 } as LessonListItem)).toBe(3);
      expect(instance()['difficultyOf']({ difficulty: 0 } as LessonListItem)).toBe(1);
      expect(instance()['difficultyOf']({ difficulty: null } as LessonListItem)).toBeNull();
    });

    it('onLanguageChange met à jour le filtre et recharge', async () => {
      configure([makeModule()]);
      await ready();
      const listSpy = spyOn(TestBed.inject(ModuleService), 'listCurriculum').and.callThrough();
      instance()['onLanguageChange']('fr');
      await fixture.whenStable();
      expect(instance()['languageFilter']()).toBe('fr');
      expect(listSpy).toHaveBeenCalled();
    });

    it('toggleDrafts ignoré si non MODDER', async () => {
      configure([makeModule()]);
      await ready();
      await instance()['toggleDrafts'](true);
      expect(instance()['includeDrafts']()).toBeFalse();
    });

    it('toggleDrafts actif pour MODDER recharge et persiste', async () => {
      isModdeurSig.set(true);
      configure([makeModule()]);
      await ready();
      await instance()['toggleDrafts'](true);
      expect(instance()['includeDrafts']()).toBeTrue();
      expect(JSON.parse(localStorage.getItem('pvzf.filters.tutorial')!).includeDrafts).toBeTrue();
    });

    it('restorePrefs restaure includeDrafts seulement pour un MODDER', async () => {
      localStorage.setItem('pvzf.filters.tutorial', JSON.stringify({ includeDrafts: true }));
      isModdeurSig.set(true);
      configure([makeModule()]);
      await ready();
      expect(instance()['includeDrafts']()).toBeTrue();
    });

    it('includeDrafts persisté sans effet pour un non-MODDER (aucune requête de brouillons)', async () => {
      localStorage.setItem('pvzf.filters.tutorial', JSON.stringify({ includeDrafts: true }));
      configure([makeModule()]);
      const listSpy = spyOn(TestBed.inject(ModuleService), 'listCurriculum').and.callThrough();
      await ready();
      expect(listSpy).toHaveBeenCalledTimes(1);
      expect(listSpy.calls.mostRecent().args[0]?.includeDrafts).toBeUndefined();
    });

    it('rôle MODDER+ connu après l hydratation : recharge une fois avec la pref brouillons et la progression', async () => {
      localStorage.setItem('pvzf.filters.tutorial', JSON.stringify({ includeDrafts: true }));
      isReadySig.set(false);
      configure([makeModule()]);
      const listSpy = spyOn(TestBed.inject(ModuleService), 'listCurriculum').and.callThrough();
      const getProgress = jasmine.createSpy('getProgress').and.returnValue(of([]));
      (TestBed.inject(ProgressService) as unknown as { getProgress: jasmine.Spy }).getProgress = getProgress;
      await ready();
      expect(listSpy).toHaveBeenCalledTimes(1);
      expect(getProgress).not.toHaveBeenCalled();

      isModdeurSig.set(true);
      isLoggedSig.set(true);
      isReadySig.set(true);
      fixture.detectChanges();
      expect(instance()['loading']()).withContext('cursus affiché conservé pendant le rechargement').toBeFalse();
      await fixture.whenStable();

      expect(listSpy).toHaveBeenCalledTimes(2);
      expect(listSpy.calls.mostRecent().args[0]?.includeDrafts).toBeTrue();
      expect(getProgress).toHaveBeenCalled();
      expect(instance()['includeDrafts']()).toBeTrue();
    });

    it('toggleReorder / toggleToc gating', async () => {
      configure([makeModule()]);
      await ready();
      instance()['toggleToc']();
      expect(instance()['tocOpen']()).toBeTrue();
      instance()['toggleReorder'](); // non MODDER => inerte
      expect(instance()['reorderMode']()).toBeFalse();
      isModdeurSig.set(true);
      instance()['toggleReorder']();
      expect(instance()['reorderMode']()).toBeTrue();
    });

    it('trackBySlug retourne le slug', async () => {
      configure([makeModule()]);
      await ready();
      expect(instance()['trackBySlug'](0, { slug: 'x' })).toBe('x');
    });
  });

  // --- Drag and drop ---------------------------------------------------------
  describe('réorganisation', () => {
    function instance(): CurriculumComponent {
      return fixture.componentInstance;
    }

    it('dropModule sans déplacement est inerte', async () => {
      isModdeurSig.set(true);
      configure([makeModule(), makeModule({ id: 2, slug: 'mod2' })]);
      await ready();
      const reorder = spyOn(TestBed.inject(ModuleService), 'reorder').and.returnValue(of({} as ServiceResult));
      await instance()['dropModule']({ previousIndex: 1, currentIndex: 1 } as CdkDragDrop<ModuleDetail[]>);
      expect(reorder).not.toHaveBeenCalled();
    });

    it('dropModule réordonne et persiste', async () => {
      isModdeurSig.set(true);
      configure([makeModule({ id: 1, slug: 'a' }), makeModule({ id: 2, slug: 'b' })]);
      await ready();
      const reorder = spyOn(TestBed.inject(ModuleService), 'reorder').and.returnValue(of({} as ServiceResult));
      const success = spyOn(TestBed.inject(ToastService), 'success');
      await instance()['dropModule']({ previousIndex: 0, currentIndex: 1 } as CdkDragDrop<ModuleDetail[]>);
      expect(reorder).toHaveBeenCalledWith([2, 1]);
      expect(success).toHaveBeenCalled();
    });

    it('dropLesson réordonne les leçons d un module', async () => {
      isModdeurSig.set(true);
      configure([makeModule()]);
      await ready();
      const reorder = spyOn(TestBed.inject(LessonService), 'reorder').and.returnValue(of({} as ServiceResult));
      await instance()['dropLesson']({ previousIndex: 0, currentIndex: 1 } as CdkDragDrop<LessonListItem[]>, 1);
      expect(reorder).toHaveBeenCalledWith(1, [11, 10]);
    });

    it('dropLesson module introuvable => inerte', async () => {
      isModdeurSig.set(true);
      configure([makeModule()]);
      await ready();
      const reorder = spyOn(TestBed.inject(LessonService), 'reorder');
      await instance()['dropLesson']({ previousIndex: 0, currentIndex: 1 } as CdkDragDrop<LessonListItem[]>, 999);
      expect(reorder).not.toHaveBeenCalled();
    });

    it('persistOrder : erreur => toast + rechargement', async () => {
      isModdeurSig.set(true);
      configure([makeModule({ id: 1, slug: 'a' }), makeModule({ id: 2, slug: 'b' })]);
      await ready();
      spyOn(TestBed.inject(ModuleService), 'reorder').and.returnValue(
        throwError(() => ({ error: { message: 'reorder-fail' } })),
      );
      const error = spyOn(TestBed.inject(ToastService), 'error');
      await instance()['dropModule']({ previousIndex: 0, currentIndex: 1 } as CdkDragDrop<ModuleDetail[]>);
      expect(error).toHaveBeenCalledWith('reorder-fail');
    });
  });
});
