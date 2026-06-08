import { CanActivateFn } from '@angular/router';

import { roleGuard } from './role-guard.factory';

/**
 * Exige une session active + rôle modder.
 * - Non connecté → page de connexion localisée.
 * - Connecté sans le rôle → racine localisée.
 */
export const isModderGuard: CanActivateFn = roleGuard({
  requireRole: (auth) => auth.isModder(),
  redirectWhenUnauthed: (lang) => ['/', lang, 'login'],
  redirectWhenDenied: (lang) => ['/', lang],
});
