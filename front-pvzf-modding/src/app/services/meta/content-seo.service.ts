import { inject, Injectable } from '@angular/core';
import { TranslateService } from '@ngx-translate/core';

import { MetaService } from './meta.service';
import { buildSiteUrl, siteConfig } from '../../site.config';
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
export type ContentSeoKind = 'module' | 'lesson' | 'topic-question' | 'topic-tutorial';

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
  createdAt?: string | null;
  updatedAt?: string | null;
  /** Cle i18n du libelle de section pour le fil d'Ariane (ex. 'nav.forum'). */
  breadcrumbSectionKey: string;
  /** Chemin neutre de la section pour le fil d'Ariane (ex. 'forum', 'tutorial'). */
  breadcrumbSectionPath: string;

  // --- Champs enrichis lecon (kind === 'lesson') ---
  /** Duree de lecture en minutes (-> ISO 8601 PT#M pour timeRequired). */
  readingMinutes?: number | null;
  /** Difficulte 1..3 (-> educationalLevel). */
  difficulty?: number | null;
  /** Slug du module parent (-> isPartOf Course canonique). */
  moduleSlug?: string | null;

  // --- Champs enrichis module (kind === 'module') ---
  /** Mini-cours du module (-> hasPart pour le schema Course). */
  lessons?: ReadonlyArray<{ slug: string; title: string; language: string }>;

  // --- Champs enrichis topic (kind === 'topic-question' | 'topic-tutorial') ---
  /** Nombre de commentaires (-> answerCount / commentCount). */
  commentCount?: number | null;
  /** Score net (upvotes - downvotes) du topic. */
  score?: number | null;
  /** Id de la reponse acceptee (non nul => question resolue). */
  acceptedAnswerId?: number | null;
  /** Corps de la reponse acceptee (si disponible). */
  acceptedAnswerBody?: string | null;
  /** Auteur de la reponse acceptee. */
  acceptedAnswerAuthor?: string | null;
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

  apply(input: ContentSeoInput): void {
    const self: ContentVariant = { language: input.language, slug: input.slug };
    const canonical = contentCanonicalUrl(input.basePath, self);
    const title = `${input.title} - ${siteConfig.name}`;
    const description = toMetaDescription(input.description) || this.translate.instant('seo.default.description');
    const image = buildSiteUrl(siteConfig.defaultOgImagePath);
    const translations = input.translations ?? [];

    this.metaService.updateTitle(title);
    this.metaService.updateDescription(description);
    this.metaService.updateCanonical(canonical);
    this.metaService.updateRobots(input.indexable ? 'index, follow' : 'noindex, nofollow');
    this.metaService.updateAlternates(
      input.indexable ? contentAlternates(input.basePath, self, translations) : [],
    );

    this.metaService.updateOgTitle(title);
    this.metaService.updateOgDescription(description);
    this.metaService.updateOgUrl(canonical);
    this.metaService.updateOgImage(image);
    this.metaService.updateOgType('article');
    this.metaService.updateOgLocale(ogLocale(input.language));
    this.metaService.updateOgLocaleAlternates(
      input.indexable ? translations.map((t) => ogLocale(t.language)) : [],
    );

    this.metaService.updateTwitterCard('summary_large_image');
    this.metaService.updateTwitterTitle(title);
    this.metaService.updateTwitterDescription(description);
    this.metaService.updateTwitterImage(image);

    this.metaService.setJsonLd('content', input.indexable ? this.buildJsonLd(input, canonical, description, image) : null);
    this.metaService.setJsonLd('breadcrumb', input.indexable ? this.buildBreadcrumb(input) : null);
  }

  /** Page de contenu introuvable (404 applicative) : neutralise l'indexation. */
  applyNotFound(): void {
    this.metaService.updateRobots('noindex, nofollow');
    this.metaService.updateAlternates([]);
    this.metaService.clearJsonLd();
  }

  private buildJsonLd(
    input: ContentSeoInput,
    canonical: string,
    description: string,
    image: string,
  ): object {
    const org = {
      '@type': 'Organization',
      name: siteConfig.name,
      url: buildSiteUrl('/'),
    };

    const common = {
      '@context': 'https://schema.org',
      inLanguage: input.language,
      url: canonical,
      ...(input.authorName ? { author: { '@type': 'Person', name: input.authorName } } : {}),
      ...(input.createdAt ? { datePublished: input.createdAt } : {}),
      ...(input.updatedAt || input.createdAt
        ? { dateModified: input.updatedAt ?? input.createdAt }
        : {}),
    };

    switch (input.kind) {
      case 'topic-question': {
        const commentCount = input.commentCount ?? null;
        const score = input.score ?? null;
        const hasAccepted =
          input.acceptedAnswerId != null && input.acceptedAnswerBody != null;
        return {
          '@context': 'https://schema.org',
          '@type': 'QAPage',
          inLanguage: input.language,
          url: canonical,
          mainEntity: {
            '@type': 'Question',
            name: input.title,
            text: description,
            inLanguage: input.language,
            ...(input.authorName ? { author: { '@type': 'Person', name: input.authorName } } : {}),
            ...(input.createdAt ? { dateCreated: input.createdAt } : {}),
            ...(commentCount != null ? { answerCount: commentCount } : {}),
            ...(score != null
              ? {
                  interactionStatistic: {
                    '@type': 'InteractionCounter',
                    interactionType: 'https://schema.org/VoteAction',
                    userInteractionCount: score,
                  },
                }
              : {}),
            ...(hasAccepted
              ? {
                  acceptedAnswer: {
                    '@type': 'Answer',
                    text: input.acceptedAnswerBody,
                    ...(input.acceptedAnswerAuthor
                      ? { author: { '@type': 'Person', name: input.acceptedAnswerAuthor } }
                      : {}),
                  },
                }
              : {}),
          },
        };
      }
      case 'topic-tutorial': {
        const commentCount = input.commentCount ?? null;
        return {
          ...common,
          '@type': 'DiscussionForumPosting',
          headline: input.title,
          description,
          image,
          mainEntityOfPage: canonical,
          ...(commentCount != null ? { commentCount } : {}),
        };
      }
      case 'lesson': {
        const moduleCanonical =
          input.moduleSlug
            ? buildSiteUrl(`/${input.language}/tutorial/module/${input.moduleSlug}`)
            : null;
        const timeRequired =
          input.readingMinutes != null && input.readingMinutes > 0
            ? `PT${input.readingMinutes}M`
            : null;
        const eduLevel =
          input.difficulty != null
            ? (input.difficulty === 1
                ? 'Beginner'
                : input.difficulty === 2
                  ? 'Intermediate'
                  : 'Advanced')
            : null;
        return {
          ...common,
          '@type': 'TechArticle',
          headline: input.title,
          description,
          image,
          mainEntityOfPage: canonical,
          ...(timeRequired ? { timeRequired } : {}),
          ...(eduLevel ? { educationalLevel: eduLevel } : {}),
          ...(moduleCanonical
            ? { isPartOf: { '@type': 'Course', url: moduleCanonical } }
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
          name: input.title,
          description,
          image,
          url: canonical,
          inLanguage: input.language,
          provider: org,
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
