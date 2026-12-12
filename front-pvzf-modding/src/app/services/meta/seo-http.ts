import { canonicalLanguage, textDirection } from '../../models/i18n/i18n.model';
import { NOINDEX_ROBOTS, SEO_INDEXABLE_ATTRIBUTE } from '../../site.config';

/**
 * Règles HTTP du SEO appliquées par le serveur SSR (`server.ts`) autour du rendu
 * Angular : fonctions pures, testables sans Express.
 */

/**
 * Forme canonique d'un chemin localisé : langue dans sa casse canonique (alias
 * résolus : `/EN` -> `/en`, `/zh` -> `/zh-Hans`), sans slash final ni slash doublé.
 * Renvoie le chemin cible d'une redirection permanente, ou null si le chemin est
 * déjà canonique ou ne commence pas par une langue.
 */
export const canonicalLocalizedPath = (pathname: string): string | null => {
  const segments = pathname.split('/').filter(Boolean);
  const lang = canonicalLanguage(segments[0]);
  if (!lang) return null;
  const canonical = `/${[lang, ...segments.slice(1)].join('/')}`;
  return canonical === pathname ? null : canonical;
};

/** Contenu de la `<meta name="robots">` du HTML rendu, ou null si absente. */
export const robotsMetaContent = (html: string): string | null => {
  const tag = /<meta\b[^>]*\bname=["']robots["'][^>]*>/i.exec(html)?.[0];
  return tag ? (/\bcontent=["']([^"']*)["']/i.exec(tag)?.[1] ?? null) : null;
};

/**
 * Coquille servie sans rendu serveur (`RenderMode.Client` : espaces privés) : Angular
 * ne marque `ng-server-context` que sur un rendu serveur.
 */
export const isClientRenderedShell = (html: string): boolean => !/\bng-server-context=/.test(html);

/**
 * En-tête `X-Robots-Tag` d'une page HTML : `noindex` hors production et pour toute
 * coquille sans contenu serveur ; sinon miroir de la meta robots posée par la route
 * (source unique : données de route, cf. `seo()`). null => pas d'en-tête.
 */
export const robotsHeaderFor = (html: string, siteIndexable: boolean): string | null => {
  if (!siteIndexable || isClientRenderedShell(html)) return NOINDEX_ROBOTS;
  const meta = robotsMetaContent(html);
  return meta && /\bnoindex\b/i.test(meta) ? meta : null;
};

/**
 * Normalise `<html>` : `lang` et `dir` de la langue de l'URL (filet de sécurité des
 * coquilles client, dont le `lang` est celui, statique, de index.html) et indexabilité
 * du site transmise au navigateur (`data-seo-indexable`, lue par `resolveSeoIndexable`).
 */
export const stampHtmlRoot = (html: string, lang: string, siteIndexable: boolean): string =>
  html.replace(/<html\b[^>]*>/i, (tag) => {
    const cleaned = tag.replace(/\s+(?:lang|dir|data-seo-indexable)="[^"]*"/gi, '');
    return cleaned.replace(
      /^<html\b/i,
      `<html lang="${lang}" dir="${textDirection(lang)}" ${SEO_INDEXABLE_ATTRIBUTE}="${siteIndexable}"`,
    );
  });
