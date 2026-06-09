import { CanActivateFn } from '@angular/router';

import { roleGuard } from './role-guard.factory';

/**
 * Exige une session active + rôle moddeur (contribution tutoriels).
 * - Non connecté → page de connexion localisée.
 * - Connecté sans le rôle → racine localisée.
 */
export const isModdeurGuard: CanActivateFn = roleGuard({
  requireRole: (auth) => auth.isModdeur(),
  redirectWhenUnauthed: (lang) => ['/', lang, 'login'],
  redirectWhenDenied: (lang) => ['/', lang],
});
