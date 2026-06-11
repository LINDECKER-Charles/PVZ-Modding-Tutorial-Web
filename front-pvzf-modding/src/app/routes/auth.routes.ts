import { Routes } from '@angular/router';

import { ConfirmEmailComponent } from '../components/auth/confirm-email/confirm-email.component';
import { ForgotPasswordComponent } from '../components/auth/forgot-password/forgot-password.component';
import { LoginComponent } from '../components/auth/login/login.component';
import { RegisterComponent } from '../components/auth/register/register.component';
import { ResetPasswordComponent } from '../components/auth/reset-password/reset-password.component';
import { VerifyEmailComponent } from '../components/auth/verify-email/verify-email.component';
import { authGuard } from '../guards/auth.guard';
import { NoAuthGuard } from '../guards/no-auth.guard';

/**
 * Domaine auth (un seul chunk : tous les exports vivent dans ce module).
 * Les chemins du domaine ne partagent pas de préfixe d'URL commun (`login`,
 * `register`, `check-email`...) : un export par préfixe, monté en lazy par
 * `app.routes.ts` qui porte le chemin et les données SEO (héritées ici par
 * l'enfant `path: ''` via `paramsInheritanceStrategy: 'always'`). Les guards
 * restent sur la route du composant, comme avant le découpage.
 */
export const AUTH_LOGIN_ROUTES: Routes = [
  { path: '', component: LoginComponent, canActivate: [NoAuthGuard] },
];

export const AUTH_REGISTER_ROUTES: Routes = [
  { path: '', component: RegisterComponent, canActivate: [NoAuthGuard] },
];

export const AUTH_CHECK_EMAIL_ROUTES: Routes = [
  { path: '', component: ConfirmEmailComponent, canActivate: [authGuard] },
];

export const AUTH_VERIFY_ROUTES: Routes = [{ path: '', component: VerifyEmailComponent }];

export const AUTH_FORGOT_PASSWORD_ROUTES: Routes = [
  { path: '', component: ForgotPasswordComponent, canActivate: [NoAuthGuard] },
];

export const AUTH_RESET_ROUTES: Routes = [{ path: '', component: ResetPasswordComponent }];
