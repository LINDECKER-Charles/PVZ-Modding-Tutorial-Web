import { CanActivateFn, Router } from '@angular/router';
import { inject } from '@angular/core';
import { AuthService } from '../services/request/auth.service';
import { map } from 'rxjs/operators';

export const isModderGuard: CanActivateFn = () => {

  const auth = inject(AuthService);
  const router = inject(Router);

  // rapide si déjà chargé
  if (auth.isLogged() && auth.isModder()) {
    return true;
  }

  return auth.ensureSession().pipe(
    map(success => {

      if (!success) {
        return router.createUrlTree(['/login']);
      }

      if (!auth.isModder()) {
        return router.createUrlTree(['/']); // ou page forbidden
      }

      return true;
    })
  );
};
