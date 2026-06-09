import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { signal } from '@angular/core';
import { TranslateModule } from '@ngx-translate/core';
import { of } from 'rxjs';

import { CurriculumComponent } from './curriculum';
import { ModuleService } from '../../../services/request/tutorial/module.service';
import { LessonService } from '../../../services/request/tutorial/lesson.service';
import { ProgressService } from '../../../services/request/tutorial/progress.service';
import { AuthService } from '../../../services/request/auth.service';
import { ToastService } from '../../../services/toaster/toast.service';
import { LanguageService } from '../../../services/core/language';
import { ModuleDetail } from '../../../models/tutorial/tutorial.model';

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
    author: { id: 1, username: 'mod', slug: 'mod', role: 'MODDER' } as any,
    createdAt: '2026-01-01T00:00:00Z',
    lessons: [
      { id: 10, slug: 'l1', title: 'Lesson 1', order: 0, status: 'published', readingMinutes: 12, difficulty: 2 },
      { id: 11, slug: 'l2', title: 'Lesson 2', order: 1, status: 'published', readingMinutes: 8, difficulty: 1 },
    ],
    translations: [{ language: 'fr', slug: 'demarrer', title: 'Démarrer' }],
    ...over,
  };
}

describe('CurriculumComponent', () => {
  let fixture: ComponentFixture<CurriculumComponent>;

  // Signaux pilotables par test.
  const progressSig = signal<ReadonlyMap<number, 'done' | 'in_progress'>>(new Map());
  const isModdeurSig = signal(false);
  const isLoggedSig = signal(false);

  let moduleStub: Partial<ModuleService>;

  function configure(modules: ModuleDetail[]): void {
    progressSig.set(new Map());

    moduleStub = {
      listCurriculum: () => of(modules.map((m) => ({ slug: m.slug }) as any)),
      getBySlug: (slug: string) => of(modules.find((m) => m.slug === slug)!),
      reorder: () => of({ success: true } as any),
    };

    TestBed.configureTestingModule({
      imports: [CurriculumComponent, TranslateModule.forRoot()],
      providers: [
        provideRouter([]),
        { provide: ModuleService, useValue: moduleStub },
        { provide: LessonService, useValue: { reorder: () => of({ success: true } as any) } },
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
          },
        },
        { provide: ToastService, useValue: { success: () => {}, error: () => {} } },
        {
          provide: LanguageService,
          useValue: { current: () => 'en', languages: () => [] },
        },
      ],
    });

    fixture = TestBed.createComponent(CurriculumComponent);
  }

  afterEach(() => {
    isModdeurSig.set(false);
    isLoggedSig.set(false);
    progressSig.set(new Map());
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

  it('rend les libellés de langues disponibles du module', async () => {
    configure([makeModule()]);
    const el = await ready();
    const labels = Array.from(el.querySelectorAll('.module-lang')).map((n) => n.textContent?.trim());
    expect(labels).toContain('English');
    expect(labels).toContain('Français');
  });
});
