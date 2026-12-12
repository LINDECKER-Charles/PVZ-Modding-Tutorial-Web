import { ActivatedRouteSnapshot } from '@angular/router';

/**
 * Jeton à usage unique d'un lien envoyé par e-mail (vérification, réinitialisation). Il voyage
 * dans le fragment (`#token=…`), que le navigateur n'envoie jamais au serveur : absent des
 * journaux (nginx, edge, API) et de l'en-tête Referer. La forme `?token=` des liens envoyés
 * avant ce changement reste lue.
 */
export function linkToken(route: Pick<ActivatedRouteSnapshot, 'fragment' | 'queryParamMap'>): string | null {
  const fromFragment = new URLSearchParams(route.fragment ?? '').get('token');
  return fromFragment || route.queryParamMap.get('token');
}
