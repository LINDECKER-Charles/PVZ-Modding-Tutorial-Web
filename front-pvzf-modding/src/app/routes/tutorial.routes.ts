import { Routes } from '@angular/router';

import { isModdeurGuard } from '../guards/is-moddeur.guard';
import { seo } from './seo';

/**
 * Domaine tutoriel (un seul chunk), monté en lazy par `app.routes.ts` sous les
 * préfixes `tutorial/blocks` (wrapper séparé : chemin indexable, données SEO
 * statiques requises pour la sitemap) puis `tutorial` (qui porte les données SEO
 * de la racine, héritées par l'enfant `path: ''`).
 */
export const TUTORIAL_BLOCKS_ROUTES: Routes = [
  {
    path: '',
    loadComponent: () =>
      import('../components/tutorial/block-library/block-library').then(
        (m) => m.BlockLibraryComponent,
      ),
  },
];

export const TUTORIAL_ROUTES: Routes = [
  {
    path: '',
    loadComponent: () =>
      import('../components/tutorial/curriculum/curriculum').then((m) => m.CurriculumComponent),
  },
  {
    path: 'import',
    loadComponent: () =>
      import('../components/tutorial/module-import/module-import').then(
        (m) => m.ModuleImportComponent,
      ),
    canActivate: [isModdeurGuard],
    ...seo('seo.tutorialImport.title', null, '/tutorial', {
      indexable: false,
    }),
  },
  {
    path: 'module/new',
    loadComponent: () =>
      import('../components/tutorial/module-editor/module-editor').then(
        (m) => m.ModuleEditorComponent,
      ),
    canActivate: [isModdeurGuard],
    ...seo('seo.moduleNew.title', null, '/tutorial', {
      indexable: false,
    }),
  },
  {
    path: 'module/:slug/edit',
    loadComponent: () =>
      import('../components/tutorial/module-editor/module-editor').then(
        (m) => m.ModuleEditorComponent,
      ),
    canActivate: [isModdeurGuard],
    ...seo('seo.moduleEdit.title', null, '/tutorial', {
      indexable: false,
    }),
  },
  {
    path: 'module/:moduleId/lecon/new',
    loadComponent: () =>
      import('../components/tutorial/lesson-editor/lesson-editor').then(
        (m) => m.LessonEditorComponent,
      ),
    canActivate: [isModdeurGuard],
    ...seo('seo.lessonNew.title', null, '/tutorial', {
      indexable: false,
    }),
  },
  {
    // Apercu lecture seule d'un module : declare APRES `module/new` (route statique)
    // et `module/:slug/edit` (plus specifique) pour ne pas les masquer.
    path: 'module/:slug',
    loadComponent: () =>
      import('../components/tutorial/module-detail/module-detail').then(
        (m) => m.ModuleDetailComponent,
      ),
    ...seo(
      'seo.module.title',
      'seo.module.description',
      '/tutorial',
      { changeFrequency: 'weekly', priority: 0.7 },
      true,
    ),
  },
  {
    path: 'lecon/:slug/edit',
    loadComponent: () =>
      import('../components/tutorial/lesson-editor/lesson-editor').then(
        (m) => m.LessonEditorComponent,
      ),
    canActivate: [isModdeurGuard],
    ...seo('seo.lessonEdit.title', null, '/tutorial', {
      indexable: false,
    }),
  },
  {
    path: 'lecon/:slug',
    loadComponent: () =>
      import('../components/tutorial/lesson-detail/lesson-detail').then(
        (m) => m.LessonDetailComponent,
      ),
    ...seo(
      'seo.lesson.title',
      'seo.lesson.description',
      '/tutorial',
      { changeFrequency: 'weekly', priority: 0.7 },
      true,
    ),
  },
];
