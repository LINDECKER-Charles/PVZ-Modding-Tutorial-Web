import { CanActivateFn, Router } from '@angular/router';
import { inject } from '@angular/core';
import { AuthService } from '../services/request/auth.service';
import { map } from 'rxjs/operators';

export const NoAuthGuard: CanActivateFn = () => {

  const auth = inject(AuthService);
  const router = inject(Router);

  // déjà connecté → redirection immédiate
  if (auth.isLogged()) {
    return router.createUrlTree(['/profil']);
  }

  return auth.ensureSession().pipe(
    map((user) => user ? router.createUrlTree(['/profil']) : true)
  );
};
