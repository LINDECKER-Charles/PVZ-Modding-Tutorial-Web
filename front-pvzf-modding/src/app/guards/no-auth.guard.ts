import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { map } from 'rxjs/operators';

import { AuthService } from '../services/request/auth.service';
import { LanguageService } from '../services/core/language';

/**
 * Garde « invité » : interdit l'accès aux utilisateurs déjà authentifiés.
 *
 * Sémantique inverse de {@link roleGuard} (un utilisateur connecté est *refusé*),
 * elle conserve donc sa propre implémentation. Connecté → profil localisé.
 */
export const NoAuthGuard: CanActivateFn = () => {
  const auth = inject(AuthService);
  const router = inject(Router);
  const lang = inject(LanguageService).current();

  const profil = () => router.createUrlTree(['/', lang, 'profil']);

  // déjà connecté → redirection immédiate
  if (auth.isLogged()) {
    return profil();
  }

  return auth.ensureSession().pipe(map((user) => (user ? profil() : true)));
};
