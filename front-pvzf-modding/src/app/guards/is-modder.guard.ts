import { CanActivateFn, Router } from '@angular/router';
import { inject } from '@angular/core';
import { AuthService } from '../services/request/auth.service';
import { LanguageService } from '../services/core/language';
import { map } from 'rxjs/operators';

export const isModderGuard: CanActivateFn = () => {

  const auth = inject(AuthService);
  const router = inject(Router);
  const lang = inject(LanguageService).current();

  // rapide si déjà chargé
  if (auth.isLogged() && auth.isModder()) {
    return true;
  }

  return auth.ensureSession().pipe(
    map(success => {

      if (!success) {
        return router.createUrlTree(['/', lang, 'login']);
      }

      if (!auth.isModder()) {
        return router.createUrlTree(['/', lang]); // ou page forbidden
      }

      return true;
    })
  );
};
