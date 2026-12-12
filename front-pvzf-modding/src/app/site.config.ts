import { InjectionToken } from '@angular/core';

import { environment } from '../environments/environment';

export const siteConfig = {
  name: environment.appName,
  siteUrl: environment.siteUrl.replace(/\/+$/, ''),
  // Image de partage par défaut : PNG optimisé (feature 08) — les scrapers OG
  // (Facebook/Discord/Twitter) ne supportent pas le SVG. Carrée : carte `summary`.
  defaultOgImagePath: '/assets/pvzf/fusion-logo.png',
  defaultOgImageSize: { width: 1254, height: 1254 },
  // Handle Twitter/X du site (ex. '@pvzfmodding'). Emis comme twitter:site si non vide.
  twitterSiteHandle: '' as string,
  // Handle Twitter/X de l'auteur. Emis comme twitter:creator si non vide.
  twitterCreatorHandle: '' as string,
} as const;

export const buildSiteUrl = (path = '/'): string => {
  const normalizedPath = path.startsWith('/') ? path : `/${path}`;
  return `${siteConfig.siteUrl}${normalizedPath}`;
};

/** Directive robots des pages exclues de l'index (privées, 404, hors production). */
export const NOINDEX_ROBOTS = 'noindex, nofollow';

/** Attribut de `<html>` par lequel le serveur transmet l'indexabilité au navigateur. */
export const SEO_INDEXABLE_ATTRIBUTE = 'data-seo-indexable';

/**
 * Indexation du site par les moteurs : la production seule l'autorise.
 * - Serveur : `PVZF_SEO_INDEXABLE` (`true` / `false`) prime sur le défaut du build ;
 *   l'image docker est non indexable par défaut, staging et local le restent donc tant
 *   que l'environnement ne pose pas explicitement la variable à `true`.
 * - Navigateur : reflet posé par le serveur sur `<html data-seo-indexable>` (absent =>
 *   non indexable), pour que la navigation côté client ne réécrive pas un `index`.
 */
export const resolveSeoIndexable = (): boolean => {
  if (typeof process !== 'undefined' && process.env) {
    const flag = process.env['PVZF_SEO_INDEXABLE']?.trim().toLowerCase();
    if (flag === 'true') return true;
    if (flag === 'false') return false;
    return environment.seoIndexable;
  }
  return globalThis.document?.documentElement?.getAttribute(SEO_INDEXABLE_ATTRIBUTE) === 'true';
};

export const SEO_INDEXABLE = new InjectionToken<boolean>('SEO_INDEXABLE', {
  providedIn: 'root',
  factory: resolveSeoIndexable,
});
