import { CanActivateFn } from '@angular/router';

import { roleGuard } from './role-guard.factory';

/**
 * Exige une session active + rôle modérateur (modération forum / contenus / signalements).
 * - Non connecté → page de connexion localisée.
 * - Connecté sans le rôle → racine localisée.
 */
export const isModeratorGuard: CanActivateFn = roleGuard({
  requireRole: (auth) => auth.isModerator(),
  redirectWhenUnauthed: (lang) => ['/', lang, 'login'],
  redirectWhenDenied: (lang) => ['/', lang],
});
