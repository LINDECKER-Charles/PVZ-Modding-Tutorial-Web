import { CanActivateFn, Router } from '@angular/router';
import { inject } from '@angular/core';
import { AuthService } from '../services/request/auth.service';
import { LanguageService } from '../services/core/language';
import { map } from 'rxjs/operators';

export const NoAuthGuard: CanActivateFn = () => {

  const auth = inject(AuthService);
  const router = inject(Router);
  const lang = inject(LanguageService).current();

  // déjà connecté → redirection immédiate
  if (auth.isLogged()) {
    return router.createUrlTree(['/', lang, 'profil']);
  }

  return auth.ensureSession().pipe(
    map((user) => user ? router.createUrlTree(['/', lang, 'profil']) : true)
  );
};
