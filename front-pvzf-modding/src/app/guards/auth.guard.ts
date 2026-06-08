import { CanActivateFn, Router } from '@angular/router';
import { inject } from '@angular/core';
import { AuthService } from '../services/request/auth.service';
import { LanguageService } from '../services/core/language';
import { map } from 'rxjs/operators';

export const authGuard: CanActivateFn = () => {

  const auth = inject(AuthService);
  const router = inject(Router);
  const lang = inject(LanguageService).current();

  // déjà connecté → rapide
  if (auth.isLogged()) {
    return true;
  }

  // sinon on tente init()
  return auth.ensureSession().pipe(
    map(success => {
      if (success) {
        return true;
      }

      // pas connecté → redirect
      return router.createUrlTree(['/', lang, 'login']);
    })
  );
};
