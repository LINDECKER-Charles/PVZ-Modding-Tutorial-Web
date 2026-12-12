import { CanActivateFn } from '@angular/router';

import { roleGuard } from './role-guard.factory';

/**
 * Exige une session active + rôle SUPER_ADMIN (sections d'infrastructure : sauvegardes).
 * - Non connecté → page de connexion localisée.
 * - Connecté sans le rôle → racine localisée.
 */
export const isSuperAdminGuard: CanActivateFn = roleGuard({
  requireRole: (auth) => auth.isSuperAdmin(),
  redirectWhenUnauthed: (lang) => ['/', lang, 'login'],
  redirectWhenDenied: (lang) => ['/', lang],
});
