import { Routes } from '@angular/router';

import { AboutComponent } from '../components/misc/about/about.component';

/**
 * Pages transverses (recherche, à-propos, contact, légal), un seul chunk.
 * Chaque préfixe d'URL est monté en lazy par `app.routes.ts`, qui porte les
 * données SEO (toutes ces pages sont indexables : données statiques requises
 * pour la sitemap), héritées ici par l'enfant `path: ''`. Les `loadComponent`
 * existants sont conservés tels quels.
 */
export const SEARCH_ROUTES: Routes = [
  {
    path: '',
    loadComponent: () =>
      import('../components/search/discovery/discovery').then((m) => m.DiscoveryComponent),
  },
];

export const ABOUT_ROUTES: Routes = [{ path: '', component: AboutComponent }];

export const CONTACT_ROUTES: Routes = [
  {
    path: '',
    loadComponent: () =>
      import('../components/misc/contact/contact.component').then((m) => m.ContactComponent),
  },
];

export const LEGAL_NOTICE_ROUTES: Routes = [
  {
    path: '',
    loadComponent: () =>
      import('../components/misc/legal/legal-notice/legal-notice.component').then(
        (m) => m.LegalNoticeComponent,
      ),
  },
];

export const PRIVACY_POLICY_ROUTES: Routes = [
  {
    path: '',
    loadComponent: () =>
      import('../components/misc/legal/privacy-policy/privacy-policy.component').then(
        (m) => m.PrivacyPolicyComponent,
      ),
  },
];

export const TERMS_ROUTES: Routes = [
  {
    path: '',
    loadComponent: () =>
      import('../components/misc/legal/terms/terms.component').then((m) => m.TermsComponent),
  },
];
