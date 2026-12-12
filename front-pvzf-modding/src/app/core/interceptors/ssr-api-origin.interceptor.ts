import { HttpInterceptorFn } from '@angular/common/http';
import { InjectionToken, inject } from '@angular/core';
import { environment } from '../../../environments/environment';

/**
 * Origine interne de l'API (ex. `http://pvzf-modding-api:8080`) pour les requêtes
 * émises pendant le rendu SSR. Fournie par `app.config.server.ts` depuis
 * `PVZF_API_ORIGIN` ; nulle côté navigateur.
 */
export const SSR_API_ORIGIN = new InjectionToken<string | null>('SSR_API_ORIGIN', {
  providedIn: 'root',
  factory: () => null,
});

/**
 * Build `docker` : pages et API partagent l'origine publique. Côté Node, un appel à
 * cette origine ferait l'aller-retour par l'edge (ou viserait le conteneur SSR
 * lui-même en local) : on le redirige vers l'API interne du stack. La clé du cache de
 * transfert SSR -> navigateur reste publique grâce à HTTP_TRANSFER_CACHE_ORIGIN_MAP.
 */
export const ssrApiOriginInterceptor: HttpInterceptorFn = (req, next) => {
  const origin = inject(SSR_API_ORIGIN);
  if (!origin) return next(req);

  const publicApiPrefix = `${environment.apiUrl}/api/`;
  if (environment.apiUrl && req.url.startsWith(publicApiPrefix)) {
    return next(req.clone({ url: `${origin}/api/${req.url.slice(publicApiPrefix.length)}` }));
  }
  return next(req);
};
