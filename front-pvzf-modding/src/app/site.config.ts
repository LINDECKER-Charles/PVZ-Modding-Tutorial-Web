import { environment } from '../environments/environment';

export const siteConfig = {
  name: environment.appName,
  siteUrl: environment.siteUrl.replace(/\/+$/, ''),
  defaultOgImagePath: '/favicon.svg',
} as const;

export const buildSiteUrl = (path = '/'): string => {
  const normalizedPath = path.startsWith('/') ? path : `/${path}`;
  return `${siteConfig.siteUrl}${normalizedPath}`;
};
