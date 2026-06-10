import { environment } from '../environments/environment';

export const siteConfig = {
  name: environment.appName,
  siteUrl: environment.siteUrl.replace(/\/+$/, ''),
  // Image de partage par défaut : PNG optimisé (feature 08) — les scrapers OG
  // (Facebook/Discord/Twitter) ne supportent pas le SVG.
  defaultOgImagePath: '/assets/pvzf/fusion-logo.png',
  // Handle Twitter/X du site (ex. '@pvzfmodding'). Emis comme twitter:site si non vide.
  twitterSiteHandle: '' as string,
  // Handle Twitter/X de l'auteur. Emis comme twitter:creator si non vide.
  twitterCreatorHandle: '' as string,
} as const;

export const buildSiteUrl = (path = '/'): string => {
  const normalizedPath = path.startsWith('/') ? path : `/${path}`;
  return `${siteConfig.siteUrl}${normalizedPath}`;
};
