import { CanActivateFn } from '@angular/router';

import { roleGuard } from './role-guard.factory';

/** Exige une session active. Sinon → page de connexion localisée. */
export const authGuard: CanActivateFn = roleGuard({
  redirectWhenDenied: (lang) => ['/', lang, 'login'],
});
