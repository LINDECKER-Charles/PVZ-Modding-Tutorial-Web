import { inject, Injectable } from '@angular/core';
import { TranslateService } from '@ngx-translate/core';

import { MetaService, ShareImage } from './meta.service';
import { ResponseStatusService } from './response-status.service';
import { buildSiteUrl, NOINDEX_ROBOTS, siteConfig } from '../../site.config';
import { DEFAULT_LANGUAGE } from '../../models/i18n/i18n.model';

/** Variante d'un contenu traduit : langue BCP-47 + slug reel dans cette langue. */
export interface ContentVariant {
  language: string;
  slug: string;
}

/** Locale Open Graph (format `ll_CC`) par langue supportee. */
export const OG_LOCALES: Readonly<Record<string, string>> = {
  'zh-Hans': 'zh_CN',
  en: 'en_US',
  es: 'es_ES',
  fr: 'fr_FR',
  vi: 'vi_VN',
  ja: 'ja_JP',
  ko: 'ko_KR',
  uk: 'uk_UA',
};

export const ogLocale = (language: string): string =>
  OG_LOCALES[language] ?? OG_LOCALES[DEFAULT_LANGUAGE];

/** URL canonique d'un contenu : langue du contenu + slug reel. */
export const contentCanonicalUrl = (basePath: string, variant: ContentVariant): string =>
  buildSiteUrl(`/${variant.language}/${basePath}/${variant.slug}`);

/**
 * Alternates hreflang d'un contenu traduit, a partir des VRAIES variantes du
 * groupe de traductions (slugs differents par langue). Reciproque : inclut la page
 * elle-meme. `x-default` pointe la version en langue par defaut si elle existe.
 * Contenu sans traduction => aucune balise.
 */
export const contentAlternates = (
  basePath: string,
  self: ContentVariant,
  translations: readonly ContentVariant[] = [],
): { hreflang: string; href: string }[] => {
  const byLanguage = new Map<string, ContentVariant>();
  byLanguage.set(self.language, self);
  for (const t of translations) {
    if (!byLanguage.has(t.language)) byLanguage.set(t.language, t);
  }

  if (byLanguage.size <= 1) return [];

  const alternates = [...byLanguage.values()].map((variant) => ({
    hreflang: variant.language,
    href: contentCanonicalUrl(basePath, variant),
  }));

  const fallback = byLanguage.get(DEFAULT_LANGUAGE);
  if (fallback) {
    alternates.push({ hreflang: 'x-default', href: contentCanonicalUrl(basePath, fallback) });
  }

  return alternates;
};

/**
 * URL absolue d'une image de contenu : https externe telle quelle, chemin du site
 * (`/uploads/...` ou `uploads/...`, resolu contre `<base href="/">`) prefixe de
 * l'origine publique ; null pour le reste (data URI, http en clair, `//hote`).
 */
export const absoluteImageUrl = (url: string | null | undefined): string | null => {
  const value = url?.trim();
  if (!value) return null;
  if (/^[a-z][a-z0-9+.-]*:/i.test(value)) return /^https:\/\//i.test(value) ? value : null;
  if (value.startsWith('//')) return null;
  return buildSiteUrl(value.replace(/^(\.\/)+/, ''));
};

/** Premiere image markdown (`![alt](url "titre")`) d'un texte, en URL absolue. */
export const firstMarkdownImage = (markdown: string | null | undefined): ShareImage | null => {
  if (!markdown) return null;
  for (const match of markdown.matchAll(/!\[([^\]]*)\]\(\s*<?([^\s)>]+)>?(?:\s+"[^"]*")?\s*\)/g)) {
    const url = absoluteImageUrl(match[2]);
    if (url) return { url, alt: match[1].trim() || null };
  }
  return null;
};

/** Ancre `@id` partagee de l'organisation editrice (graphe JSON-LD coherent entre pages). */
export const organizationId = (): string => buildSiteUrl('/#organization');

/** Organisation editrice du site (JSON-LD), logo = image de partage par defaut. */
export const siteOrganization = (): Record<string, unknown> => ({
  '@type': 'Organization',
  '@id': organizationId(),
  name: siteConfig.name,
  url: buildSiteUrl('/'),
  logo: {
    '@type': 'ImageObject',
    url: buildSiteUrl(siteConfig.defaultOgImagePath),
    width: siteConfig.defaultOgImageSize.width,
    height: siteConfig.defaultOgImageSize.height,
  },
});

/** Nettoie un markdown/texte libre en description meta (~160 caracteres). */
export const toMetaDescription = (raw: string | null | undefined, max = 160): string => {
  if (!raw) return '';
  const text = raw
    .replace(/```[\s\S]*?```/g, ' ')
    .replace(/`([^`]*)`/g, '$1')
    .replace(/!\[[^\]]*\]\([^)]*\)/g, ' ')
    .replace(/\[([^\]]*)\]\([^)]*\)/g, '$1')
    .replace(/[#>*_~|-]+/g, ' ')
    .replace(/\s+/g, ' ')
    .trim();
  if (text.length <= max) return text;
  return `${text.slice(0, max - 1).trimEnd()}…`;
};

/** Type de page de contenu : pilote `og:type` et le schema JSON-LD. */
export type ContentSeoKind = 'module' | 'lesson' | 'topic';

/** Longueur maximale du texte d'un sujet repris dans le JSON-LD (`text`). */
const JSON_LD_TEXT_MAX = 5000;

export interface ContentSeoInput {
  kind: ContentSeoKind;
  /** Chemin applicatif neutre de la section : 'tutorial/module', 'tutorial/lecon', 'forum'. */
  basePath: string;
  slug: string;
  /** Langue (BCP-47) du CONTENU. */
  language: string;
  /** Titre brut du contenu (sans le nom du site). */
  title: string;
  description?: string | null;
  /** Autres variantes publiees du groupe de traductions (self exclu). */
  translations?: readonly ContentVariant[];
  /** false => brouillon/archive/masque : noindex, pas d'alternates. */
  indexable: boolean;
  authorName?: string | null;
  /** Slug public de l'auteur (-> URL de profil dans le JSON-LD). */
  authorSlug?: string | null;
  createdAt?: string | null;
  updatedAt?: string | null;
  /** Image propre au contenu (partage + JSON-LD) ; a defaut, image du site. */
  image?: ShareImage | null;
  /** Cle i18n du libelle de section pour le fil d'Ariane (ex. 'nav.forum'). */
  breadcrumbSectionKey: string;
  /** Chemin neutre de la section pour le fil d'Ariane (ex. 'forum', 'tutorial'). */
  breadcrumbSectionPath: string;

  // --- Champs enrichis lecon (kind === 'lesson') ---
  /** Duree de lecture en minutes (-> ISO 8601 PT#M pour timeRequired). */
  readingMinutes?: number | null;
  /** Difficulte 1..3 (-> educationalLevel). */
  difficulty?: number | null;
  /** Slug du module parent (-> isPartOf, reference au Course du module). */
  moduleSlug?: string | null;

  // --- Champs enrichis module (kind === 'module') ---
  /** Mini-cours publies du module (-> hasPart du schema Course). */
  lessons?: ReadonlyArray<{ slug: string; title: string; language: string }>;

  // --- Champs enrichis sujet (kind === 'topic') ---
  /** Corps complet du sujet (-> `text` du DiscussionForumPosting). */
  body?: string | null;
  /** Nombre de vues (-> interactionStatistic ViewAction). */
  viewCount?: number | null;
}

/**
 * SEO des pages de contenu (module / mini-cours / sujet forum) : canonical propre
 * par langue, hreflang reciproques via le groupe de traductions, OG/Twitter,
 * og:locale(+alternates) et JSON-LD `inLanguage` -- le tout via `MetaService`,
 * donc rendu cote serveur (SSR) comme cote client.
 */
@Injectable({ providedIn: 'root' })
export class ContentSeoService {
  private readonly metaService = inject(MetaService);
  private readonly translate = inject(TranslateService);
  private readonly responseStatus = inject(ResponseStatusService);

  apply(input: ContentSeoInput): void {
    const self: ContentVariant = { language: input.language, slug: input.slug };
    const canonical = contentCanonicalUrl(input.basePath, self);
    const title = `${input.title} - ${siteConfig.name}`;
    const description = toMetaDescription(input.description) || this.translate.instant('seo.default.description');
    const image = input.image?.url ? { url: input.image.url, alt: input.image.alt || input.title } : null;
    const translations = input.translations ?? [];

    this.metaService.updateTitle(title);
    this.metaService.updateDescription(description);
    this.metaService.updateCanonical(canonical);
    this.metaService.updateRobots(input.indexable ? 'index, follow' : NOINDEX_ROBOTS);
    this.metaService.updateAlternates(
      input.indexable ? contentAlternates(input.basePath, self, translations) : [],
    );

    this.metaService.updateOgTitle(title);
    this.metaService.updateOgDescription(description);
    this.metaService.updateOgUrl(canonical);
    this.metaService.updateShareImage(image);
    this.metaService.updateOgType('article');
    this.metaService.updateOgLocale(ogLocale(input.language));
    this.metaService.updateOgLocaleAlternates(
      input.indexable ? translations.map((t) => ogLocale(t.language)) : [],
    );

    this.metaService.updateTwitterTitle(title);
    this.metaService.updateTwitterDescription(description);

    const imageUrl = image?.url ?? buildSiteUrl(siteConfig.defaultOgImagePath);
    this.metaService.setJsonLd('content', input.indexable ? this.buildJsonLd(input, canonical, description, imageUrl) : null);
    this.metaService.setJsonLd('breadcrumb', input.indexable ? this.buildBreadcrumb(input) : null);
  }

  /** Contenu introuvable : vrai 404 cote serveur, indexation neutralisee. */
  applyNotFound(): void {
    this.responseStatus.notFound();
    this.neutralize();
  }

  /**
   * Echec de chargement autre que 404 (API indisponible) : 503 cote serveur pour que
   * les robots repassent, plutot qu'une page d'erreur indexee en 200.
   */
  applyUnavailable(): void {
    this.responseStatus.unavailable();
    this.neutralize();
  }

  private neutralize(): void {
    this.metaService.updateRobots(NOINDEX_ROBOTS);
    this.metaService.removeCanonical();
    this.metaService.updateAlternates([]);
    this.metaService.updateOgLocaleAlternates([]);
    this.metaService.clearJsonLd();
  }

  private buildJsonLd(
    input: ContentSeoInput,
    canonical: string,
    description: string,
    image: string,
  ): object {
    const author = input.authorName
      ? {
          author: {
            '@type': 'Person',
            name: input.authorName,
            ...(input.authorSlug
              ? { url: buildSiteUrl(`/${input.language}/profil/${encodeURIComponent(input.authorSlug)}`) }
              : {}),
          },
        }
      : {};
    const dates = {
      ...(input.createdAt ? { datePublished: input.createdAt } : {}),
      ...(input.updatedAt || input.createdAt
        ? { dateModified: input.updatedAt ?? input.createdAt }
        : {}),
    };
    const common = {
      '@context': 'https://schema.org',
      inLanguage: input.language,
      url: canonical,
      image,
      ...author,
      ...dates,
    };

    switch (input.kind) {
      case 'topic': {
        const views = input.viewCount ?? null;
        return {
          ...common,
          '@type': 'DiscussionForumPosting',
          '@id': `${canonical}#topic`,
          mainEntityOfPage: canonical,
          headline: input.title,
          text: toMetaDescription(input.body ?? input.description, JSON_LD_TEXT_MAX) || description,
          ...(views != null && views >= 0
            ? {
                interactionStatistic: {
                  '@type': 'InteractionCounter',
                  interactionType: 'https://schema.org/ViewAction',
                  userInteractionCount: views,
                },
              }
            : {}),
        };
      }
      case 'lesson': {
        const timeRequired =
          input.readingMinutes != null && input.readingMinutes > 0
            ? `PT${input.readingMinutes}M`
            : null;
        const level = input.difficulty != null ? difficultyLevel(input.difficulty) : null;
        return {
          ...common,
          '@type': 'TechArticle',
          '@id': `${canonical}#article`,
          mainEntityOfPage: canonical,
          headline: input.title,
          description,
          publisher: { '@id': organizationId() },
          ...(timeRequired ? { timeRequired } : {}),
          ...(level ? { educationalLevel: level } : {}),
          // Reference au Course decrit sur la page du module (meme `@id`), sans
          // le redeclarer a moitie (un Course sans nom ni description est invalide).
          ...(input.moduleSlug
            ? { isPartOf: { '@id': `${moduleCanonicalUrl(input.language, input.moduleSlug)}#course` } }
            : {}),
        };
      }
      case 'module': {
        const hasPart =
          input.lessons && input.lessons.length > 0
            ? input.lessons.map((l) => ({
                '@type': 'LearningResource',
                name: l.title,
                url: buildSiteUrl(`/${l.language}/tutorial/lecon/${l.slug}`),
                inLanguage: l.language,
              }))
            : undefined;
        return {
          ...common,
          '@type': 'Course',
          '@id': `${canonical}#course`,
          name: input.title,
          description,
          provider: siteOrganization(),
          ...(hasPart ? { hasPart } : {}),
        };
      }
    }
  }

  private buildBreadcrumb(input: ContentSeoInput): object {
    const lang = input.language;
    return {
      '@context': 'https://schema.org',
      '@type': 'BreadcrumbList',
      itemListElement: [
        {
          '@type': 'ListItem',
          position: 1,
          name: this.translate.instant('nav.home'),
          item: buildSiteUrl(`/${lang}`),
        },
        {
          '@type': 'ListItem',
          position: 2,
          name: this.translate.instant(input.breadcrumbSectionKey),
          item: buildSiteUrl(`/${lang}/${input.breadcrumbSectionPath}`),
        },
        {
          '@type': 'ListItem',
          position: 3,
          name: input.title,
          item: contentCanonicalUrl(input.basePath, { language: lang, slug: input.slug }),
        },
      ],
    };
  }
}

/** URL canonique de la page d'un module. */
const moduleCanonicalUrl = (language: string, slug: string): string =>
  contentCanonicalUrl('tutorial/module', { language, slug });

/** Difficulte 1..3 -> niveau pedagogique schema.org. */
const difficultyLevel = (difficulty: number): string =>
  difficulty <= 1 ? 'Beginner' : difficulty === 2 ? 'Intermediate' : 'Advanced';
