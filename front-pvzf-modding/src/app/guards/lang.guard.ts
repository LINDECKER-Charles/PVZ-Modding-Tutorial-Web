import { inject } from '@angular/core';
import {
  ActivatedRouteSnapshot,
  CanActivateChildFn,
  CanActivateFn,
  Router,
  RouterStateSnapshot,
} from '@angular/router';

import { canonicalLanguage } from '../models/i18n/i18n.model';
import { LanguageService } from '../services/core/language';

/**
 * Garde du segment `/:lang`.
 * - Langue invalide : redirige vers le même chemin préfixé par la langue détectée/repli.
 * - Langue valide : aligne `LanguageService` sur l'URL (sans re-navigation) puis laisse passer.
 */
export const langGuard: CanActivateFn = (
  route: ActivatedRouteSnapshot,
  state: RouterStateSnapshot,
) => {
  const language = inject(LanguageService);
  const router = inject(Router);

  const raw = route.paramMap.get('lang');
  const canonical = canonicalLanguage(raw);

  if (!canonical) {
    const target = language.detect();
    const rest = stripFirstSegment(state.url);
    return router.parseUrl(`/${target}${rest}`);
  }

  // On attend l'alignement (chargement du catalogue) avant d'activer la route :
  // garantit que les meta/titres SEO résolus sur `NavigationEnd` voient un
  // catalogue peuplé, sur SSR comme côté navigateur.
  return language.alignToUrl(canonical).then(() => true);
};

/** Même logique appliquée aux enfants (navigation entre routes du même préfixe). */
export const langChildGuard: CanActivateChildFn = (childRoute, state) =>
  langGuard(childRoute, state);

/** Retire le 1er segment de chemin (la langue invalide) en conservant query/fragment. */
const stripFirstSegment = (url: string): string => {
  const [path, ...tail] = url.split(/(?=[?#])/);
  const segments = path.split('/').filter((s) => s.length > 0);
  segments.shift();
  const rest = segments.length ? `/${segments.join('/')}` : '';
  return `${rest}${tail.join('')}`;
};
