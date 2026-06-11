import { Routes } from '@angular/router';

import { authGuard } from '../guards/auth.guard';
import { seo } from './seo';

/**
 * Domaine forum, monté en lazy sous le préfixe `forum` par `app.routes.ts`
 * (qui porte les données SEO de la racine, héritées par l'enfant `path: ''`).
 * Ordre de matching conservé : `new` (statique) avant `:slug/edit` avant `:slug`.
 */
export const FORUM_ROUTES: Routes = [
  {
    path: '',
    loadComponent: () =>
      import('../components/forum/topic-list/topic-list').then((m) => m.TopicListComponent),
  },
  {
    path: 'new',
    loadComponent: () =>
      import('../components/forum/topic-editor/topic-editor').then((m) => m.TopicEditorComponent),
    canActivate: [authGuard],
    ...seo('seo.forumNew.title', null, '/forum/new', {
      indexable: false,
    }),
  },
  {
    path: ':slug/edit',
    loadComponent: () =>
      import('../components/forum/topic-editor/topic-editor').then((m) => m.TopicEditorComponent),
    canActivate: [authGuard],
    ...seo('seo.forumEdit.title', null, '/forum', {
      indexable: false,
    }),
  },
  {
    path: ':slug',
    loadComponent: () =>
      import('../components/forum/topic-detail/topic-detail').then((m) => m.TopicDetailComponent),
    ...seo(
      'seo.topic.title',
      'seo.topic.description',
      '/forum',
      { changeFrequency: 'weekly', priority: 0.6 },
      true,
    ),
  },
];
