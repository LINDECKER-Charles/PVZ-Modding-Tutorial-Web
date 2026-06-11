import { Routes } from '@angular/router';

import { FriendList } from '../components/user/friend-list/friend-list';
import { DeleteAccountComponent } from '../components/user/profil/delete-account/delete-account.component';
import { EditEmailComponent } from '../components/user/profil/edit-email/edit-email.component';
import { EditNameComponent } from '../components/user/profil/edit-name/edit-name.component';
import { EditPasswordComponent } from '../components/user/profil/edit-password/edit-password.component';
import { EditSlugComponent } from '../components/user/profil/edit-slug/edit-slug.component';
import { ProfilComponent } from '../components/user/profil/profil.component';
import { PublicProfileComponent } from '../components/user/public-profile/public-profile.component';
import { ToggleVisibilityComponent } from '../components/user/profil/toggle-visibility/toggle-visibility.component';
import { authGuard } from '../guards/auth.guard';
import { seo } from './seo';

/**
 * Domaine utilisateur (un seul chunk), monté en lazy sous les préfixes `profil`,
 * `friend`, `notifications` et `messages` par `app.routes.ts` (qui porte les
 * données SEO des racines de préfixe, héritées par les enfants `path: ''`).
 * Les sous-chemins portent leurs propres données ici ; les guards restent sur
 * la route du composant. Toutes ces pages sont noindex.
 */
export const USER_PROFILE_ROUTES: Routes = [
  // `''` = /profil : données SEO héritées du wrapper.
  { path: '', component: ProfilComponent, canActivate: [authGuard] },
  {
    path: 'password-change',
    component: EditPasswordComponent,
    canActivate: [authGuard],
    ...seo('seo.editPassword.title', null, '/profil/password-change', {
      indexable: false,
    }),
  },
  {
    path: 'email-change',
    component: EditEmailComponent,
    canActivate: [authGuard],
    ...seo('seo.editEmail.title', null, '/profil/email-change', {
      indexable: false,
    }),
  },
  {
    path: 'name-change',
    component: EditNameComponent,
    canActivate: [authGuard],
    ...seo('seo.editName.title', null, '/profil/name-change', {
      indexable: false,
    }),
  },
  {
    path: 'slug-change',
    component: EditSlugComponent,
    canActivate: [authGuard],
    ...seo('seo.editSlug.title', null, '/profil/slug-change', {
      indexable: false,
    }),
  },
  {
    path: 'visibility',
    component: ToggleVisibilityComponent,
    canActivate: [authGuard],
    ...seo('seo.visibility.title', null, '/profil/visibility', {
      indexable: false,
    }),
  },
  {
    path: 'delete-account',
    component: DeleteAccountComponent,
    canActivate: [authGuard],
    ...seo('seo.deleteAccount.title', null, '/profil/delete-account', {
      indexable: false,
    }),
  },
  // Profil public : déclaré en dernier (param), SANS guard d'authentification.
  {
    path: ':slug',
    component: PublicProfileComponent,
    ...seo('seo.publicProfile.title', null, '/profil', {
      indexable: false,
    }),
  },
];

export const USER_FRIEND_ROUTES: Routes = [
  { path: '', component: FriendList, canActivate: [authGuard] },
];

export const USER_NOTIFICATIONS_ROUTES: Routes = [
  {
    path: '',
    loadComponent: () =>
      import('../components/user/notifications/notifications-list').then(
        (m) => m.NotificationsListComponent,
      ),
    canActivate: [authGuard],
  },
];

export const USER_MESSAGING_ROUTES: Routes = [
  {
    path: '',
    loadComponent: () =>
      import('../components/user/messaging/messaging.component').then((m) => m.MessagingComponent),
    canActivate: [authGuard],
  },
  // Mêmes données SEO que `/messages` : héritées du wrapper (identiques à l'original).
  {
    path: ':conversationId',
    loadComponent: () =>
      import('../components/user/messaging/messaging.component').then((m) => m.MessagingComponent),
    canActivate: [authGuard],
  },
];
