import { inject } from '@angular/core';
import { RedirectFunction, Routes, UrlSegment } from '@angular/router';

import { LanguageService } from './services/core/language';
import { canonicalLanguage } from './models/i18n/i18n.model';
import { LangShellComponent } from './components/misc/lang-shell/lang-shell.component';
import { langChildGuard, langGuard } from './guards/lang.guard';
import { ConfirmEmailComponent } from './components/auth/confirm-email/confirm-email.component';
import { ForgotPasswordComponent } from './components/auth/forgot-password/forgot-password.component';
import { LoginComponent } from './components/auth/login/login.component';
import { RegisterComponent } from './components/auth/register/register.component';
import { ResetPasswordComponent } from './components/auth/reset-password/reset-password.component';
import { VerifyEmailComponent } from './components/auth/verify-email/verify-email.component';
import { AboutComponent } from './components/misc/about/about.component';
import { HomeComponent } from './components/misc/home/home.component';
import { FriendList } from './components/user/friend-list/friend-list';
import { DeleteAccountComponent } from './components/user/profil/delete-account/delete-account.component';
import { EditEmailComponent } from './components/user/profil/edit-email/edit-email.component';
import { EditNameComponent } from './components/user/profil/edit-name/edit-name.component';
import { EditPasswordComponent } from './components/user/profil/edit-password/edit-password.component';
import { EditSlugComponent } from './components/user/profil/edit-slug/edit-slug.component';
import { ProfilComponent } from './components/user/profil/profil.component';
import { PublicProfileComponent } from './components/user/public-profile/public-profile.component';
import { ToggleVisibilityComponent } from './components/user/profil/toggle-visibility/toggle-visibility.component';
import { DonationComponent } from './components/payment/donation/donation.component';
import { DonationSuccessComponent } from './components/payment/donation-success/donation-success.component';
import { DonationCancelComponent } from './components/payment/donation-cancel/donation-cancel.component';
import { DonationHistoryComponent } from './components/payment/donation-history/donation-history.component';
import { authGuard } from './guards/auth.guard';
import { isAdminGuard } from './guards/is-admin.guard';
import { isModdeurGuard } from './guards/is-moddeur.guard';
import { isModeratorGuard } from './guards/is-moderator.guard';
import { NoAuthGuard } from './guards/no-auth.guard';
import { buildSiteUrl, siteConfig } from './site.config';

export type SitemapFrequency = 'daily' | 'weekly' | 'monthly' | 'yearly';

export type SitemapConfig = {
  changeFrequency?: SitemapFrequency;
  indexable?: boolean;
  priority?: number;
};

const seo = (
  title: string,
  description: string,
  path: string,
  sitemap: SitemapConfig = {},
) => ({
  title,
  data: {
    canonical: buildSiteUrl(path),
    description,
    ogDescription: description,
    ogImage: buildSiteUrl(siteConfig.defaultOgImagePath),
    ogTitle: title,
    ogType: 'website',
    ogUrl: buildSiteUrl(path),
    robots: sitemap.indexable === false ? 'noindex, nofollow' : 'index, follow',
    sitemap: {
      changeFrequency: sitemap.changeFrequency ?? 'monthly',
      indexable: sitemap.indexable ?? true,
      priority: sitemap.priority ?? 0.5,
    },
  },
});

/**
 * Routes applicatives, montées comme enfants du segment `/:lang`.
 * Les chemins restent inchangés (sans préfixe) : le préfixe de langue est porté
 * par le parent. Guards, data SEO et imports lazy sont conservés tels quels.
 */
const localizedRoutes: Routes = [
  {
    path: '',
    component: HomeComponent,
    ...seo(`${siteConfig.name} - Accueil`, 'Starter auth, user et admin pret a reutiliser.', '/', {
      changeFrequency: 'weekly',
      priority: 1,
    }),
  },
  {
    path: 'login',
    component: LoginComponent,
    canActivate: [NoAuthGuard],
    ...seo(`${siteConfig.name} - Connexion`, 'Connexion a votre compte.', '/login', {
      changeFrequency: 'monthly',
      priority: 0.7,
    }),
  },
  {
    path: 'register',
    component: RegisterComponent,
    canActivate: [NoAuthGuard],
    ...seo(`${siteConfig.name} - Inscription`, 'Creer un compte.', '/register', {
      changeFrequency: 'monthly',
      priority: 0.8,
    }),
  },
  {
    path: 'check-email',
    component: ConfirmEmailComponent,
    canActivate: [authGuard],
    ...seo(`${siteConfig.name} - Verification email`, 'Confirmez votre email.', '/check-email', {
      indexable: false,
    }),
  },
  {
    path: 'verify',
    component: VerifyEmailComponent,
    ...seo(`${siteConfig.name} - Verification`, 'Validation de votre email.', '/verify', {
      indexable: false,
    }),
  },
  {
    path: 'send-reset-password',
    component: ForgotPasswordComponent,
    canActivate: [NoAuthGuard],
    ...seo(
      `${siteConfig.name} - Mot de passe oublie`,
      'Reinitialisation du mot de passe.',
      '/send-reset-password',
      {
        indexable: false,
      },
    ),
  },
  {
    path: 'reset',
    component: ResetPasswordComponent,
    ...seo(`${siteConfig.name} - Nouveau mot de passe`, 'Definir un nouveau mot de passe.', '/reset', {
      indexable: false,
    }),
  },
  {
    path: 'profil',
    component: ProfilComponent,
    canActivate: [authGuard],
    ...seo(`${siteConfig.name} - Profil`, 'Gerez votre profil.', '/profil', {
      indexable: false,
    }),
  },
  {
    path: 'profil/password-change',
    component: EditPasswordComponent,
    canActivate: [authGuard],
    ...seo(
      `${siteConfig.name} - Changer mot de passe`,
      'Modifier votre mot de passe.',
      '/profil/password-change',
      {
        indexable: false,
      },
    ),
  },
  {
    path: 'profil/email-change',
    component: EditEmailComponent,
    canActivate: [authGuard],
    ...seo(`${siteConfig.name} - Changer email`, 'Modifier votre adresse email.', '/profil/email-change', {
      indexable: false,
    }),
  },
  {
    path: 'profil/name-change',
    component: EditNameComponent,
    canActivate: [authGuard],
    ...seo(`${siteConfig.name} - Changer nom`, 'Modifier votre nom.', '/profil/name-change', {
      indexable: false,
    }),
  },
  {
    path: 'profil/slug-change',
    component: EditSlugComponent,
    canActivate: [authGuard],
    ...seo(`${siteConfig.name} - Changer slug`, 'Modifier votre slug public.', '/profil/slug-change', {
      indexable: false,
    }),
  },
  {
    path: 'profil/visibility',
    component: ToggleVisibilityComponent,
    canActivate: [authGuard],
    ...seo(`${siteConfig.name} - Visibilité`, 'Gérer la visibilité de votre profil.', '/profil/visibility', {
      indexable: false,
    }),
  },
  {
    path: 'profil/delete-account',
    component: DeleteAccountComponent,
    canActivate: [authGuard],
    ...seo(`${siteConfig.name} - Supprimer compte`, 'Supprimer votre compte.', '/profil/delete-account', {
      indexable: false,
    }),
  },
  {
    path: 'profil/:slug',
    component: PublicProfileComponent,
    ...seo(`${siteConfig.name} - Profil public`, 'Profil public d un utilisateur.', '/profil', {
      indexable: false,
    }),
  },
  {
    path: 'friend',
    component: FriendList,
    canActivate: [authGuard],
    ...seo(`${siteConfig.name} - Amis`, 'Gestion des demandes et de la liste d amis.', '/friend', {
      indexable: false,
    }),
  },
  {
    path: 'notifications',
    loadComponent: () =>
      import('./components/user/notifications/notifications-list').then(
        (m) => m.NotificationsListComponent,
      ),
    canActivate: [authGuard],
    ...seo(`${siteConfig.name} - Notifications`, 'Centre de notifications.', '/notifications', {
      indexable: false,
    }),
  },
  {
    path: 'messages',
    loadComponent: () =>
      import('./components/user/messaging/messaging.component').then((m) => m.MessagingComponent),
    canActivate: [authGuard],
    ...seo(`${siteConfig.name} - Messagerie`, 'Vos messages privés.', '/messages', {
      indexable: false,
    }),
  },
  {
    path: 'messages/:conversationId',
    loadComponent: () =>
      import('./components/user/messaging/messaging.component').then((m) => m.MessagingComponent),
    canActivate: [authGuard],
    ...seo(`${siteConfig.name} - Messagerie`, 'Vos messages privés.', '/messages', {
      indexable: false,
    }),
  },
  {
    path: 'forum',
    loadComponent: () =>
      import('./components/forum/topic-list/topic-list').then((m) => m.TopicListComponent),
    ...seo(
      `${siteConfig.name} - Forum`,
      'Tutoriels de modding PVZ Fusion et entraide communautaire.',
      '/forum',
      { changeFrequency: 'daily', priority: 0.9 },
    ),
  },
  {
    path: 'forum/new',
    loadComponent: () =>
      import('./components/forum/topic-editor/topic-editor').then((m) => m.TopicEditorComponent),
    canActivate: [authGuard],
    ...seo(`${siteConfig.name} - Nouveau sujet`, 'Créer un sujet ou un tutoriel.', '/forum/new', {
      indexable: false,
    }),
  },
  {
    path: 'forum/:slug/edit',
    loadComponent: () =>
      import('./components/forum/topic-editor/topic-editor').then((m) => m.TopicEditorComponent),
    canActivate: [authGuard],
    ...seo(`${siteConfig.name} - Éditer le sujet`, 'Modifier un sujet du forum.', '/forum', {
      indexable: false,
    }),
  },
  {
    path: 'forum/:slug',
    loadComponent: () =>
      import('./components/forum/topic-detail/topic-detail').then((m) => m.TopicDetailComponent),
    ...seo(`${siteConfig.name} - Forum`, 'Sujet du forum PVZ Fusion.', '/forum', {
      indexable: false,
    }),
  },
  {
    path: 'tutorial',
    loadComponent: () =>
      import('./components/tutorial/curriculum/curriculum').then((m) => m.CurriculumComponent),
    ...seo(
      `${siteConfig.name} - Tutoriel`,
      'Le cursus officiel pour apprendre à modder Plants vs. Zombies Fusion.',
      '/tutorial',
      { changeFrequency: 'weekly', priority: 0.9 },
    ),
  },
  {
    path: 'tutorial/blocks',
    loadComponent: () =>
      import('./components/tutorial/block-library/block-library').then((m) => m.BlockLibraryComponent),
    ...seo(
      `${siteConfig.name} - Bibliothèque de blocs`,
      'Catalogue des callouts et blocs pédagogiques pour les mini-cours PVZ Fusion.',
      '/tutorial/blocks',
      { changeFrequency: 'monthly', priority: 0.7 },
    ),
  },
  {
    path: 'tutorial/import',
    loadComponent: () =>
      import('./components/tutorial/module-import/module-import').then((m) => m.ModuleImportComponent),
    canActivate: [isModdeurGuard],
    ...seo(`${siteConfig.name} - Importer un module`, 'Importer un module du cursus.', '/tutorial', {
      indexable: false,
    }),
  },
  {
    path: 'tutorial/module/new',
    loadComponent: () =>
      import('./components/tutorial/module-editor/module-editor').then((m) => m.ModuleEditorComponent),
    canActivate: [isModdeurGuard],
    ...seo(`${siteConfig.name} - Nouveau module`, 'Créer un module du cursus.', '/tutorial', {
      indexable: false,
    }),
  },
  {
    path: 'tutorial/module/:slug/edit',
    loadComponent: () =>
      import('./components/tutorial/module-editor/module-editor').then((m) => m.ModuleEditorComponent),
    canActivate: [isModdeurGuard],
    ...seo(`${siteConfig.name} - Éditer le module`, 'Modifier un module du cursus.', '/tutorial', {
      indexable: false,
    }),
  },
  {
    path: 'tutorial/module/:moduleId/lecon/new',
    loadComponent: () =>
      import('./components/tutorial/lesson-editor/lesson-editor').then((m) => m.LessonEditorComponent),
    canActivate: [isModdeurGuard],
    ...seo(`${siteConfig.name} - Nouveau mini-cours`, 'Créer un mini-cours.', '/tutorial', {
      indexable: false,
    }),
  },
  {
    // Apercu lecture seule d'un module : declare APRES `module/new` (route statique)
    // et `module/:slug/edit` (plus specifique) pour ne pas les masquer.
    path: 'tutorial/module/:slug',
    loadComponent: () =>
      import('./components/tutorial/module-detail/module-detail').then((m) => m.ModuleDetailComponent),
    ...seo(
      `${siteConfig.name} - Module`,
      'Apercu d un module du cursus PVZ Fusion et de ses mini-cours.',
      '/tutorial',
      { changeFrequency: 'weekly', priority: 0.7 },
    ),
  },
  {
    path: 'tutorial/lecon/:slug/edit',
    loadComponent: () =>
      import('./components/tutorial/lesson-editor/lesson-editor').then((m) => m.LessonEditorComponent),
    canActivate: [isModdeurGuard],
    ...seo(`${siteConfig.name} - Éditer le mini-cours`, 'Modifier un mini-cours.', '/tutorial', {
      indexable: false,
    }),
  },
  {
    path: 'tutorial/lecon/:slug',
    loadComponent: () =>
      import('./components/tutorial/lesson-detail/lesson-detail').then((m) => m.LessonDetailComponent),
    ...seo(`${siteConfig.name} - Mini-cours`, 'Mini-cours du cursus PVZ Fusion.', '/tutorial', {
      indexable: false,
    }),
  },
  {
    path: 'search',
    loadComponent: () =>
      import('./components/search/discovery/discovery').then((m) => m.DiscoveryComponent),
    ...seo(
      `${siteConfig.name} - Recherche`,
      'Recherche unifiée des mini-cours, sujets du forum et tags populaires.',
      '/search',
      { changeFrequency: 'weekly', priority: 0.6 },
    ),
  },
  {
    path: 'donation',
    component: DonationComponent,
    ...seo(`${siteConfig.name} - Soutenir`, 'Soutenez le projet via un don unique ou recurrent.', '/donation'),
  },
  {
    path: 'donation/success',
    component: DonationSuccessComponent,
    ...seo(`${siteConfig.name} - Don reussi`, 'Confirmation de votre don.', '/donation/success', {
      indexable: false,
    }),
  },
  {
    path: 'donation/cancel',
    component: DonationCancelComponent,
    ...seo(`${siteConfig.name} - Don annule`, 'Don annule.', '/donation/cancel', {
      indexable: false,
    }),
  },
  {
    path: 'donation/history',
    component: DonationHistoryComponent,
    canActivate: [authGuard],
    ...seo(`${siteConfig.name} - Mes dons`, 'Historique de vos dons et gestion des abonnements.', '/donation/history', {
      indexable: false,
    }),
  },
  {
    path: 'admin',
    loadChildren: () => import('./components/admin/admin.routes').then((r) => r.ADMIN_ROUTES),
    // MODÉRATEUR+ pour atteindre l'espace ; les sections purement admin sont re-gardées
    // par isAdminGuard dans admin.routes.ts (seule la modération est ouverte aux modérateurs).
    canActivate: [isModeratorGuard],
    ...seo(`${siteConfig.name} - Admin`, 'Interface d administration.', '/admin', {
      indexable: false,
    }),
  },
  {
    path: 'about',
    component: AboutComponent,
    ...seo(`${siteConfig.name} - A propos`, 'Informations du boilerplate.', '/about', {
      changeFrequency: 'yearly',
      priority: 0.6,
    }),
  },
  {
    path: 'mentions-legales',
    loadComponent: () =>
      import('./components/misc/legal/legal-notice/legal-notice.component').then(
        (m) => m.LegalNoticeComponent,
      ),
    ...seo(
      `${siteConfig.name} - Mentions légales`,
      'Mentions légales du site : éditeur, hébergeur, propriété intellectuelle.',
      '/mentions-legales',
      { changeFrequency: 'yearly', priority: 0.3 },
    ),
  },
  {
    path: 'confidentialite',
    loadComponent: () =>
      import('./components/misc/legal/privacy-policy/privacy-policy.component').then(
        (m) => m.PrivacyPolicyComponent,
      ),
    ...seo(
      `${siteConfig.name} - Confidentialité`,
      'Politique de confidentialité (RGPD) et cookies.',
      '/confidentialite',
      { changeFrequency: 'yearly', priority: 0.3 },
    ),
  },
  {
    path: 'cgu',
    loadComponent: () =>
      import('./components/misc/legal/terms/terms.component').then((m) => m.TermsComponent),
    ...seo(
      `${siteConfig.name} - CGU`,
      "Conditions générales d'utilisation du site.",
      '/cgu',
      { changeFrequency: 'yearly', priority: 0.3 },
    ),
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
