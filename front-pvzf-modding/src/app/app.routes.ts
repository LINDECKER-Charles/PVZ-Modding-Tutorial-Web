import { inject } from '@angular/core';
import { RedirectFunction, Routes, UrlSegment } from '@angular/router';

import { LanguageService } from './services/core/language';
import { canonicalLanguage } from './models/i18n/i18n.model';
import { LangShellComponent } from './components/misc/lang-shell/lang-shell.component';
import { langChildGuard, langGuard } from './guards/lang.guard';
import { HomeComponent } from './components/misc/home/home.component';
import { isModeratorGuard } from './guards/is-moderator.guard';
import { seo } from './routes/seo';

export type { SitemapConfig, SitemapFrequency } from './routes/seo';

/**
 * Manifeste de routage : un wrapper lazy (`loadChildren`) par préfixe d'URL,
 * pointant vers les fichiers de domaine de `./routes/` (un chunk par domaine).
 *
 * Deux invariants à préserver :
 * - Sitemap : `server.ts` parcourt cet arbre STATIQUEMENT (`getSitemapEntries`) ;
 *   les données SEO de chaque chemin de premier niveau restent donc déclarées ici,
 *   sur le wrapper. À l'exécution, l'enfant `path: ''` du domaine en hérite via
 *   `paramsInheritanceStrategy: 'always'` (cf. app.config.ts) ; les sous-chemins
 *   portent leurs propres données dans le fichier de domaine.
 * - Matching : les préfixes de premier niveau sont disjoints entre domaines ;
 *   l'ordre relatif interne de chaque domaine est conservé dans son fichier
 *   (statiques avant paramètres), et le wildcard `**` reste en dernier.
 */
const localizedRoutes: Routes = [
  {
    path: '',
    component: HomeComponent,
    ...seo('seo.home.title', 'seo.home.description', '/', {
      changeFrequency: 'weekly',
      priority: 1,
    }),
  },
  // --- Auth (chunk commun ./routes/auth.routes) ---
  {
    path: 'login',
    loadChildren: () => import('./routes/auth.routes').then((m) => m.AUTH_LOGIN_ROUTES),
    ...seo('seo.login.title', 'seo.login.description', '/login', {
      changeFrequency: 'monthly',
      priority: 0.7,
    }),
  },
  {
    path: 'register',
    loadChildren: () => import('./routes/auth.routes').then((m) => m.AUTH_REGISTER_ROUTES),
    ...seo('seo.register.title', 'seo.register.description', '/register', {
      changeFrequency: 'monthly',
      priority: 0.8,
    }),
  },
  {
    path: 'check-email',
    loadChildren: () => import('./routes/auth.routes').then((m) => m.AUTH_CHECK_EMAIL_ROUTES),
    ...seo('seo.checkEmail.title', null, '/check-email', {
      indexable: false,
    }),
  },
  {
    path: 'verify',
    loadChildren: () => import('./routes/auth.routes').then((m) => m.AUTH_VERIFY_ROUTES),
    ...seo('seo.verify.title', null, '/verify', {
      indexable: false,
    }),
  },
  {
    path: 'send-reset-password',
    loadChildren: () => import('./routes/auth.routes').then((m) => m.AUTH_FORGOT_PASSWORD_ROUTES),
    ...seo('seo.forgotPassword.title', null, '/send-reset-password', {
      indexable: false,
    }),
  },
  {
    path: 'reset',
    loadChildren: () => import('./routes/auth.routes').then((m) => m.AUTH_RESET_ROUTES),
    ...seo('seo.resetPassword.title', null, '/reset', {
      indexable: false,
    }),
  },
  // --- Utilisateur (chunk commun ./routes/user.routes) ---
  {
    path: 'profil',
    loadChildren: () => import('./routes/user.routes').then((m) => m.USER_PROFILE_ROUTES),
    ...seo('seo.profile.title', null, '/profil', {
      indexable: false,
    }),
  },
  {
    path: 'friend',
    loadChildren: () => import('./routes/user.routes').then((m) => m.USER_FRIEND_ROUTES),
    ...seo('seo.friends.title', null, '/friend', {
      indexable: false,
    }),
  },
  {
    path: 'notifications',
    loadChildren: () => import('./routes/user.routes').then((m) => m.USER_NOTIFICATIONS_ROUTES),
    ...seo('seo.notifications.title', null, '/notifications', {
      indexable: false,
    }),
  },
  {
    path: 'messages',
    loadChildren: () => import('./routes/user.routes').then((m) => m.USER_MESSAGING_ROUTES),
    ...seo('seo.messages.title', null, '/messages', {
      indexable: false,
    }),
  },
  // --- Forum ---
  {
    path: 'forum',
    loadChildren: () => import('./routes/forum.routes').then((m) => m.FORUM_ROUTES),
    ...seo('seo.forum.title', 'seo.forum.description', '/forum', {
      changeFrequency: 'daily',
      priority: 0.9,
    }),
  },
  // --- Tutoriel (chunk commun ./routes/tutorial.routes) ---
  // `tutorial/blocks` est un wrapper séparé (chemin indexable : données SEO
  // statiques requises pour la sitemap), déclaré avant `tutorial` ; les deux
  // chemins statiques sont disjoints, le matching est inchangé.
  {
    path: 'tutorial/blocks',
    loadChildren: () => import('./routes/tutorial.routes').then((m) => m.TUTORIAL_BLOCKS_ROUTES),
    ...seo('seo.blocks.title', 'seo.blocks.description', '/tutorial/blocks', {
      changeFrequency: 'monthly',
      priority: 0.7,
    }),
  },
  {
    path: 'tutorial',
    loadChildren: () => import('./routes/tutorial.routes').then((m) => m.TUTORIAL_ROUTES),
    ...seo('seo.tutorial.title', 'seo.tutorial.description', '/tutorial', {
      changeFrequency: 'weekly',
      priority: 0.9,
    }),
  },
  // --- Recherche / pages transverses (chunk commun ./routes/misc.routes) ---
  {
    path: 'search',
    loadChildren: () => import('./routes/misc.routes').then((m) => m.SEARCH_ROUTES),
    ...seo('seo.search.title', 'seo.search.description', '/search', {
      changeFrequency: 'weekly',
      priority: 0.6,
    }),
  },
  // --- Paiement (dons) ---
  {
    path: 'donation',
    loadChildren: () => import('./routes/payment.routes').then((m) => m.PAYMENT_ROUTES),
    ...seo('seo.donation.title', 'seo.donation.description', '/donation'),
  },
  // --- Back-office ---
  {
    path: 'admin',
    loadChildren: () => import('./components/admin/admin.routes').then((r) => r.ADMIN_ROUTES),
    // MODÉRATEUR+ pour atteindre l'espace ; les sections purement admin sont re-gardées
    // par isAdminGuard dans admin.routes.ts (seule la modération est ouverte aux modérateurs).
    canActivate: [isModeratorGuard],
    ...seo('seo.admin.title', null, '/admin', {
      indexable: false,
    }),
  },
  {
    path: 'about',
    loadChildren: () => import('./routes/misc.routes').then((m) => m.ABOUT_ROUTES),
    ...seo('seo.about.title', 'seo.about.description', '/about', {
      changeFrequency: 'yearly',
      priority: 0.6,
    }),
  },
  {
    path: 'contact',
    loadChildren: () => import('./routes/misc.routes').then((m) => m.CONTACT_ROUTES),
    ...seo('seo.contact.title', 'seo.contact.description', '/contact', {
      changeFrequency: 'yearly',
      priority: 0.3,
    }),
  },
  {
    path: 'mentions-legales',
    loadChildren: () => import('./routes/misc.routes').then((m) => m.LEGAL_NOTICE_ROUTES),
    ...seo('seo.legalNotice.title', 'seo.legalNotice.description', '/mentions-legales', {
      changeFrequency: 'yearly',
      priority: 0.3,
    }),
  },
  {
    path: 'confidentialite',
    loadChildren: () => import('./routes/misc.routes').then((m) => m.PRIVACY_POLICY_ROUTES),
    ...seo('seo.privacy.title', 'seo.privacy.description', '/confidentialite', {
      changeFrequency: 'yearly',
      priority: 0.3,
    }),
  },
  {
    path: 'cgu',
    loadChildren: () => import('./routes/misc.routes').then((m) => m.TERMS_ROUTES),
    ...seo('seo.terms.title', 'seo.terms.description', '/cgu', {
      changeFrequency: 'yearly',
      priority: 0.3,
    }),
  },
];

/** Langue détectée (navigateur côté client, repli neutre côté SSR), via le service partagé. */
const detectLanguage = (): string => inject(LanguageService).detect();

/**
 * Redirection vers la racine localisée (`/` -> `/<lang>`), langue détectée à la volée.
 */
const redirectToDetectedRoot: RedirectFunction = () => `/${detectLanguage()}`;

/**
 * Wildcard : si le 1er segment n'est pas une langue valide, on préfixe l'URL
 * entière par la langue détectée en préservant chemin + query + fragment.
 * Si le 1er segment EST une langue valide, l'URL est une vraie 404 localisée :
 * on redirige vers la racine de cette langue.
 */
const redirectUnmatched: RedirectFunction = ({ url, queryParams, fragment }) => {
  const segments = url.map((s: UrlSegment) => s.path);
  const first = segments[0];
  const lang = canonicalLanguage(first) ?? detectLanguage();
  const rest = canonicalLanguage(first) ? '' : segments.join('/');
  const path = rest ? `/${lang}/${rest}` : `/${lang}`;

  const query = Object.entries(queryParams)
    .map(([k, v]) => `${encodeURIComponent(k)}=${encodeURIComponent(String(v))}`)
    .join('&');

  return `${path}${query ? `?${query}` : ''}${fragment ? `#${fragment}` : ''}`;
};

/**
 * Structure de routage racine :
 * - `''`     -> redirection vers `/<langue détectée>`
 * - `:lang`  -> coquille + guard de langue, parent de toutes les routes applicatives
 * - `**`     -> préfixe la langue détectée (ou racine localisée si la langue est valide)
 */
export const routes: Routes = [
  {
    path: '',
    pathMatch: 'full',
    redirectTo: redirectToDetectedRoot,
  },
  {
    path: ':lang',
    component: LangShellComponent,
    canActivate: [langGuard],
    canActivateChild: [langChildGuard],
    children: localizedRoutes,
  },
  {
    path: '**',
    redirectTo: redirectUnmatched,
  },
];
