import { environment } from '../environments/environment';

export const siteConfig = {
  name: environment.appName,
  siteUrl: environment.siteUrl.replace(/\/+$/, ''),
  // Image de partage par défaut : PNG optimisé (feature 08) — les scrapers OG
  // (Facebook/Discord/Twitter) ne supportent pas le SVG.
  defaultOgImagePath: '/assets/pvzf/fusion-logo.png',
} as const;

export const buildSiteUrl = (path = '/'): string => {
  const normalizedPath = path.startsWith('/') ? path : `/${path}`;
  return `${siteConfig.siteUrl}${normalizedPath}`;
};
