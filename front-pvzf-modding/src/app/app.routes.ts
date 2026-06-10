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

/**
 * Données SEO d'une route : clés i18n (résolues dans la langue de l'URL par `App`,
 * côté serveur comme côté client) au lieu de chaînes figées.
 * `descriptionKey` null => description générique du site (`seo.default.description`).
 * `contentSeo` true => page de contenu : canonical/hreflang/OG/JSON-LD posés par le
 * composant détail via `ContentSeoService` (slugs réels par langue), pas par `App`.
 */
const seo = (
  titleKey: string,
  descriptionKey: string | null,
  path: string,
  sitemap: SitemapConfig = {},
  contentSeo = false,
) => ({
  data: {
    canonical: buildSiteUrl(path),
    contentSeo,
    descriptionKey: descriptionKey ?? 'seo.default.description',
    ogImage: buildSiteUrl(siteConfig.defaultOgImagePath),
    ogType: 'website',
    robots: sitemap.indexable === false ? 'noindex, nofollow' : 'index, follow',
    sitemap: {
      changeFrequency: sitemap.changeFrequency ?? 'monthly',
      indexable: sitemap.indexable ?? true,
      priority: sitemap.priority ?? 0.5,
    },
    titleKey,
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
    ...seo('seo.home.title', 'seo.home.description', '/', {
      changeFrequency: 'weekly',
      priority: 1,
    }),
  },
  {
    path: 'login',
    component: LoginComponent,
    canActivate: [NoAuthGuard],
    ...seo('seo.login.title', 'seo.login.description', '/login', {
      changeFrequency: 'monthly',
      priority: 0.7,
    }),
  },
  {
    path: 'register',
    component: RegisterComponent,
    canActivate: [NoAuthGuard],
    ...seo('seo.register.title', 'seo.register.description', '/register', {
      changeFrequency: 'monthly',
      priority: 0.8,
    }),
  },
  {
    path: 'check-email',
    component: ConfirmEmailComponent,
    canActivate: [authGuard],
    ...seo('seo.checkEmail.title', null, '/check-email', {
      indexable: false,
    }),
  },
  {
    path: 'verify',
    component: VerifyEmailComponent,
    ...seo('seo.verify.title', null, '/verify', {
      indexable: false,
    }),
  },
  {
    path: 'send-reset-password',
    component: ForgotPasswordComponent,
    canActivate: [NoAuthGuard],
    ...seo('seo.forgotPassword.title', null, '/send-reset-password', {
      indexable: false,
    }),
  },
  {
    path: 'reset',
    component: ResetPasswordComponent,
    ...seo('seo.resetPassword.title', null, '/reset', {
      indexable: false,
    }),
  },
  {
    path: 'profil',
    component: ProfilComponent,
    canActivate: [authGuard],
    ...seo('seo.profile.title', null, '/profil', {
      indexable: false,
    }),
  },
  {
    path: 'profil/password-change',
    component: EditPasswordComponent,
    canActivate: [authGuard],
    ...seo('seo.editPassword.title', null, '/profil/password-change', {
      indexable: false,
    }),
  },
  {
    path: 'profil/email-change',
    component: EditEmailComponent,
    canActivate: [authGuard],
    ...seo('seo.editEmail.title', null, '/profil/email-change', {
      indexable: false,
    }),
  },
  {
    path: 'profil/name-change',
    component: EditNameComponent,
    canActivate: [authGuard],
    ...seo('seo.editName.title', null, '/profil/name-change', {
      indexable: false,
    }),
  },
  {
    path: 'profil/slug-change',
    component: EditSlugComponent,
    canActivate: [authGuard],
    ...seo('seo.editSlug.title', null, '/profil/slug-change', {
      indexable: false,
    }),
  },
  {
    path: 'profil/visibility',
    component: ToggleVisibilityComponent,
    canActivate: [authGuard],
    ...seo('seo.visibility.title', null, '/profil/visibility', {
      indexable: false,
    }),
  },
  {
    path: 'profil/delete-account',
    component: DeleteAccountComponent,
    canActivate: [authGuard],
    ...seo('seo.deleteAccount.title', null, '/profil/delete-account', {
      indexable: false,
    }),
  },
  {
    path: 'profil/:slug',
    component: PublicProfileComponent,
    ...seo('seo.publicProfile.title', null, '/profil', {
      indexable: false,
    }),
  },
  {
    path: 'friend',
    component: FriendList,
    canActivate: [authGuard],
    ...seo('seo.friends.title', null, '/friend', {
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
    ...seo('seo.notifications.title', null, '/notifications', {
      indexable: false,
    }),
  },
  {
    path: 'messages',
    loadComponent: () =>
      import('./components/user/messaging/messaging.component').then((m) => m.MessagingComponent),
    canActivate: [authGuard],
    ...seo('seo.messages.title', null, '/messages', {
      indexable: false,
    }),
  },
  {
    path: 'messages/:conversationId',
    loadComponent: () =>
      import('./components/user/messaging/messaging.component').then((m) => m.MessagingComponent),
    canActivate: [authGuard],
    ...seo('seo.messages.title', null, '/messages', {
      indexable: false,
    }),
  },
  {
    path: 'forum',
    loadComponent: () =>
      import('./components/forum/topic-list/topic-list').then((m) => m.TopicListComponent),
    ...seo('seo.forum.title', 'seo.forum.description', '/forum', {
      changeFrequency: 'daily',
      priority: 0.9,
    }),
  },
  {
    path: 'forum/new',
    loadComponent: () =>
      import('./components/forum/topic-editor/topic-editor').then((m) => m.TopicEditorComponent),
    canActivate: [authGuard],
    ...seo('seo.forumNew.title', null, '/forum/new', {
      indexable: false,
    }),
  },
  {
    path: 'forum/:slug/edit',
    loadComponent: () =>
      import('./components/forum/topic-editor/topic-editor').then((m) => m.TopicEditorComponent),
    canActivate: [authGuard],
    ...seo('seo.forumEdit.title', null, '/forum', {
      indexable: false,
    }),
  },
  {
    path: 'forum/:slug',
    loadComponent: () =>
      import('./components/forum/topic-detail/topic-detail').then((m) => m.TopicDetailComponent),
    ...seo(
      'seo.topic.title',
      'seo.topic.description',
      '/forum',
      { changeFrequency: 'weekly', priority: 0.6 },
      true,
    ),
  },
  {
    path: 'tutorial',
    loadComponent: () =>
      import('./components/tutorial/curriculum/curriculum').then((m) => m.CurriculumComponent),
    ...seo('seo.tutorial.title', 'seo.tutorial.description', '/tutorial', {
      changeFrequency: 'weekly',
      priority: 0.9,
    }),
  },
  {
    path: 'tutorial/blocks',
    loadComponent: () =>
      import('./components/tutorial/block-library/block-library').then((m) => m.BlockLibraryComponent),
    ...seo('seo.blocks.title', 'seo.blocks.description', '/tutorial/blocks', {
      changeFrequency: 'monthly',
      priority: 0.7,
    }),
  },
  {
    path: 'tutorial/import',
    loadComponent: () =>
      import('./components/tutorial/module-import/module-import').then((m) => m.ModuleImportComponent),
    canActivate: [isModdeurGuard],
    ...seo('seo.tutorialImport.title', null, '/tutorial', {
      indexable: false,
    }),
  },
  {
    path: 'tutorial/module/new',
    loadComponent: () =>
      import('./components/tutorial/module-editor/module-editor').then((m) => m.ModuleEditorComponent),
    canActivate: [isModdeurGuard],
    ...seo('seo.moduleNew.title', null, '/tutorial', {
      indexable: false,
    }),
  },
  {
    path: 'tutorial/module/:slug/edit',
    loadComponent: () =>
      import('./components/tutorial/module-editor/module-editor').then((m) => m.ModuleEditorComponent),
    canActivate: [isModdeurGuard],
    ...seo('seo.moduleEdit.title', null, '/tutorial', {
      indexable: false,
    }),
  },
  {
    path: 'tutorial/module/:moduleId/lecon/new',
    loadComponent: () =>
      import('./components/tutorial/lesson-editor/lesson-editor').then((m) => m.LessonEditorComponent),
    canActivate: [isModdeurGuard],
    ...seo('seo.lessonNew.title', null, '/tutorial', {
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
      'seo.module.title',
      'seo.module.description',
      '/tutorial',
      { changeFrequency: 'weekly', priority: 0.7 },
      true,
    ),
  },
  {
    path: 'tutorial/lecon/:slug/edit',
    loadComponent: () =>
      import('./components/tutorial/lesson-editor/lesson-editor').then((m) => m.LessonEditorComponent),
    canActivate: [isModdeurGuard],
    ...seo('seo.lessonEdit.title', null, '/tutorial', {
      indexable: false,
    }),
  },
  {
    path: 'tutorial/lecon/:slug',
    loadComponent: () =>
      import('./components/tutorial/lesson-detail/lesson-detail').then((m) => m.LessonDetailComponent),
    ...seo(
      'seo.lesson.title',
      'seo.lesson.description',
      '/tutorial',
      { changeFrequency: 'weekly', priority: 0.7 },
      true,
    ),
  },
  {
    path: 'search',
    loadComponent: () =>
      import('./components/search/discovery/discovery').then((m) => m.DiscoveryComponent),
    ...seo('seo.search.title', 'seo.search.description', '/search', {
      changeFrequency: 'weekly',
      priority: 0.6,
    }),
  },
  {
    path: 'donation',
    component: DonationComponent,
    ...seo('seo.donation.title', 'seo.donation.description', '/donation'),
  },
  {
    path: 'donation/success',
    component: DonationSuccessComponent,
    ...seo('seo.donationSuccess.title', null, '/donation/success', {
      indexable: false,
    }),
  },
  {
    path: 'donation/cancel',
    component: DonationCancelComponent,
    ...seo('seo.donationCancel.title', null, '/donation/cancel', {
      indexable: false,
    }),
  },
  {
    path: 'donation/history',
    component: DonationHistoryComponent,
    canActivate: [authGuard],
    ...seo('seo.donationHistory.title', null, '/donation/history', {
      indexable: false,
    }),
  },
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
    component: AboutComponent,
    ...seo('seo.about.title', 'seo.about.description', '/about', {
      changeFrequency: 'yearly',
      priority: 0.6,
    }),
  },
  {
    path: 'contact',
    loadComponent: () =>
      import('./components/misc/contact/contact.component').then((m) => m.ContactComponent),
    ...seo('seo.contact.title', 'seo.contact.description', '/contact', {
      changeFrequency: 'yearly',
      priority: 0.3,
    }),
  },
  {
    path: 'mentions-legales',
    loadComponent: () =>
      import('./components/misc/legal/legal-notice/legal-notice.component').then(
        (m) => m.LegalNoticeComponent,
      ),
    ...seo('seo.legalNotice.title', 'seo.legalNotice.description', '/mentions-legales', {
      changeFrequency: 'yearly',
      priority: 0.3,
    }),
  },
  {
    path: 'confidentialite',
    loadComponent: () =>
      import('./components/misc/legal/privacy-policy/privacy-policy.component').then(
        (m) => m.PrivacyPolicyComponent,
      ),
    ...seo('seo.privacy.title', 'seo.privacy.description', '/confidentialite', {
      changeFrequency: 'yearly',
      priority: 0.3,
    }),
  },
  {
    path: 'cgu',
    loadComponent: () =>
      import('./components/misc/legal/terms/terms.component').then((m) => m.TermsComponent),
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
