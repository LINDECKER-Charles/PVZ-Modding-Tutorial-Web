import { CanActivateFn } from '@angular/router';

import { roleGuard } from './role-guard.factory';

/**
 * Exige une session active + rôle admin.
 * - Non connecté → page de connexion localisée.
 * - Connecté sans le rôle → racine localisée.
 */
export const isAdminGuard: CanActivateFn = roleGuard({
  requireRole: (auth) => auth.isAdmin(),
  redirectWhenUnauthed: (lang) => ['/', lang, 'login'],
  redirectWhenDenied: (lang) => ['/', lang],
});
