import {
  HttpErrorResponse,
  HttpInterceptorFn
} from '@angular/common/http';
import { inject } from '@angular/core';
import { BehaviorSubject, throwError } from 'rxjs';
import { catchError, filter, switchMap, take } from 'rxjs/operators';
import { AuthService } from '../../services/request/auth.service';

let isRefreshing = false;
const refreshSubject = new BehaviorSubject<boolean | null>(null);

export const authInterceptor: HttpInterceptorFn = (req, next) => {

  const auth = inject(AuthService);

  const request = req.clone({
    withCredentials: true
  });
  return next(request).pipe(
    catchError((error: HttpErrorResponse) => {

      if (error.status !== 401) {
        return throwError(() => error);
      }

      if (
        req.url.includes('/auth/refresh') ||
        req.url.includes('/auth/login') ||
        req.url.includes('/auth/register')
      ) {
        return throwError(() => error);
      }

      // Refresh déjà en cours : on attend son issue puis on rejoue (ou on propage l'échec).
      if (isRefreshing) {
        return refreshSubject.pipe(
          filter((value): value is boolean => value !== null),
          take(1),
          switchMap((success) => success ? next(request) : throwError(() => error))
        );
      }

      // Premier 401 : on lance le refresh, partagé avec les requêtes concurrentes.
      isRefreshing = true;
      refreshSubject.next(null);

      return auth.refresh().pipe(
        switchMap(success => {
          isRefreshing = false;
          refreshSubject.next(success);

          if (!success) {
            return throwError(() => error);
          }

          return next(request);
        }),
        catchError(err => {
          isRefreshing = false;
          refreshSubject.next(false);

          return throwError(() => err);
        })
      );
    })
  );
};
