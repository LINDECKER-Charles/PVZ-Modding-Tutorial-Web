import { inject } from '@angular/core';
import { CanActivateFn, Router, UrlTree } from '@angular/router';
import { map } from 'rxjs/operators';

import { AuthService } from '../services/request/auth.service';
import { LanguageService } from '../services/core/language';

/**
 * Options de configuration d'une garde de rôle.
 *
 * - `requireRole` : prédicat supplémentaire évalué une fois la session établie
 *   (ex. `auth.isAdmin()`). Absent → seule la connexion est requise.
 * - `redirectWhenDenied` : cible de redirection lorsque l'utilisateur est connecté
 *   mais ne satisfait pas `requireRole`.
 * - `redirectWhenUnauthed` : cible de redirection lorsque l'utilisateur n'est pas
 *   connecté. Par défaut, identique à `redirectWhenDenied`.
 */
export interface RoleGuardOptions {
  requireRole?: (auth: AuthService) => boolean;
  redirectWhenDenied: (lang: string) => unknown[];
  redirectWhenUnauthed?: (lang: string) => unknown[];
}

/**
 * Fabrique de gardes basées sur le rôle.
 *
 * Encapsule le pattern commun : injection (`AuthService`/`Router`/`LanguageService`),
 * fast-path synchrone via `isLogged()` et repli asynchrone via `ensureSession()`.
 * La sémantique de redirection distingue « non connecté » de « connecté mais refusé ».
 */
export function roleGuard(opts: RoleGuardOptions): CanActivateFn {
  const unauthedRedirect = opts.redirectWhenUnauthed ?? opts.redirectWhenDenied;

  return () => {
    const auth = inject(AuthService);
    const router = inject(Router);
    const lang = inject(LanguageService).current();

    const passesRole = () => !opts.requireRole || opts.requireRole(auth);

    const resolve = (session: unknown): true | UrlTree => {
      if (!session) {
        return router.createUrlTree(unauthedRedirect(lang));
      }
      if (!passesRole()) {
        return router.createUrlTree(opts.redirectWhenDenied(lang));
      }
      return true;
    };

    // Session déjà établie et rôle satisfait → décision synchrone immédiate.
    if (auth.isLogged() && passesRole()) {
      return true;
    }

    return auth.ensureSession().pipe(map(resolve));
  };
}
