import { DOCUMENT, inject, Injectable } from '@angular/core';
import { Meta, Title } from '@angular/platform-browser';

import { buildSiteUrl, NOINDEX_ROBOTS, SEO_INDEXABLE, siteConfig } from '../../site.config';

/** Image de partage d'une page (URL absolue). */
export interface ShareImage {
  url: string;
  alt?: string | null;
}

@Injectable({
  providedIn: 'root',
})
export class MetaService {
  private readonly meta = inject(Meta);
  private readonly title = inject(Title);
  private readonly document = inject(DOCUMENT);
  /** Hors production, toute page reste `noindex` quelle que soit la directive demandée. */
  private readonly siteIndexable = inject(SEO_INDEXABLE);

  updateTitle(value: string): void {
    this.title.setTitle(value);
  }

  updateDescription(value: string): void {
    this.meta.updateTag({ name: 'description', content: value });
  }

  updateCanonical(value: string): void {
    let link = this.document.querySelector<HTMLLinkElement>("link[rel='canonical']");

    if (!link) {
      link = this.document.createElement('link');
      link.setAttribute('rel', 'canonical');
      this.document.head.appendChild(link);
    }

    link.setAttribute('href', value);
  }

  /** Retire le canonical (pages non indexables : 404, privées) et l'`og:url` associé. */
  removeCanonical(): void {
    this.document.querySelectorAll("link[rel='canonical']").forEach((node) => node.remove());
    this.meta.removeTag("property='og:url'");
  }

  /**
   * Réécrit l'ensemble des `<link rel="alternate" hreflang>` (SEO multilingue).
   * Purge les balises gérées précédemment puis réémet la liste fournie.
   */
  updateAlternates(alternates: { hreflang: string; href: string }[]): void {
    this.document
      .querySelectorAll("link[rel='alternate'][data-managed-hreflang]")
      .forEach((node) => node.remove());

    const head = this.document.head;
    for (const alt of alternates) {
      const link = this.document.createElement('link');
      link.setAttribute('rel', 'alternate');
      link.setAttribute('hreflang', alt.hreflang);
      link.setAttribute('href', alt.href);
      link.setAttribute('data-managed-hreflang', '');
      head.appendChild(link);
    }
  }

  updateRobots(value: string): void {
    this.meta.updateTag({ name: 'robots', content: this.siteIndexable ? value : NOINDEX_ROBOTS });
  }

  updateOgTitle(value: string): void {
    this.meta.updateTag({ property: 'og:title', content: value });
    // og:site_name accompagne systématiquement le bloc OG (posé sur chaque page).
    this.meta.updateTag({ property: 'og:site_name', content: siteConfig.name });
  }

  updateOgDescription(value: string): void {
    this.meta.updateTag({ property: 'og:description', content: value });
  }

  updateOgUrl(value: string): void {
    this.meta.updateTag({ property: 'og:url', content: value });
  }

  /**
   * Pose `og:image` ; `og:image:alt` est toujours émis (repli sur le nom du site).
   * Dimensions émises seulement si connues (image par défaut), retirées sinon.
   */
  updateOgImage(value: string, altText?: string, size?: { width: number; height: number }): void {
    this.meta.updateTag({ property: 'og:image', content: value });
    this.meta.updateTag({ property: 'og:image:alt', content: altText?.trim() || siteConfig.name });
    if (size) {
      this.meta.updateTag({ property: 'og:image:width', content: String(size.width) });
      this.meta.updateTag({ property: 'og:image:height', content: String(size.height) });
    } else {
      this.meta.removeTag("property='og:image:width'");
      this.meta.removeTag("property='og:image:height'");
    }
  }

  /**
   * Image de partage OG + Twitter. Image de contenu => carte `summary_large_image` ;
   * à défaut, logo carré du site (dimensions connues) => carte `summary`, qui ne le
   * recadre pas en 2:1.
   */
  updateShareImage(image?: ShareImage | null): void {
    if (image?.url) {
      this.updateOgImage(image.url, image.alt ?? undefined);
      this.updateTwitterCard('summary_large_image');
      this.updateTwitterImage(image.url, image.alt ?? undefined);
      return;
    }
    const fallback = buildSiteUrl(siteConfig.defaultOgImagePath);
    this.updateOgImage(fallback, siteConfig.name, siteConfig.defaultOgImageSize);
    this.updateTwitterCard('summary');
    this.updateTwitterImage(fallback, siteConfig.name);
  }

  updateOgImageAlt(value: string): void {
    this.meta.updateTag({ property: 'og:image:alt', content: value });
  }

  updateOgSiteName(value: string): void {
    this.meta.updateTag({ property: 'og:site_name', content: value });
  }

  updateOgType(value: string): void {
    this.meta.updateTag({ property: 'og:type', content: value });
  }

  updateOgLocale(value: string): void {
    this.meta.updateTag({ property: 'og:locale', content: value });
  }

  /**
   * Réécrit l'ensemble des `og:locale:alternate` (plusieurs balises de même
   * propriété : purge puis réémission, comme pour les hreflang).
   */
  updateOgLocaleAlternates(locales: string[]): void {
    this.document
      .querySelectorAll("meta[property='og:locale:alternate']")
      .forEach((node) => node.remove());

    for (const locale of locales) {
      this.meta.addTag({ property: 'og:locale:alternate', content: locale });
    }
  }

  /**
   * Pose (ou remplace) un script JSON-LD identifié, rendu côté serveur comme côté
   * client. `data` null => suppression du script.
   */
  setJsonLd(id: string, data: object | null): void {
    const selector = `script[type='application/ld+json'][data-seo-jsonld='${id}']`;
    this.document.querySelectorAll(selector).forEach((node) => node.remove());
    if (!data) return;

    const script = this.document.createElement('script');
    script.setAttribute('type', 'application/ld+json');
    script.setAttribute('data-seo-jsonld', id);
    // `<` échappé : neutralise toute fermeture de balise via contenu utilisateur.
    script.textContent = JSON.stringify(data).replaceAll('<', '\\u003c');
    this.document.head.appendChild(script);
  }

  /** Purge tous les scripts JSON-LD gérés (changement de page). */
  clearJsonLd(): void {
    this.document
      .querySelectorAll("script[type='application/ld+json'][data-seo-jsonld]")
      .forEach((node) => node.remove());
  }

  updateTwitterTitle(value: string): void {
    this.meta.updateTag({ name: 'twitter:title', content: value });
  }

  updateTwitterDescription(value: string): void {
    this.meta.updateTag({ name: 'twitter:description', content: value });
  }

  updateTwitterCard(value: string): void {
    this.meta.updateTag({ name: 'twitter:card', content: value });
    // Handles facultatifs : émis uniquement s'ils sont configurés.
    if (siteConfig.twitterSiteHandle)
      this.meta.updateTag({ name: 'twitter:site', content: siteConfig.twitterSiteHandle });
    if (siteConfig.twitterCreatorHandle)
      this.meta.updateTag({ name: 'twitter:creator', content: siteConfig.twitterCreatorHandle });
  }

  updateTwitterImage(value: string, altText?: string): void {
    this.meta.updateTag({ name: 'twitter:image', content: value });
    this.meta.updateTag({ name: 'twitter:image:alt', content: altText?.trim() || siteConfig.name });
  }

  updateTwitterSite(value: string): void {
    if (value) this.meta.updateTag({ name: 'twitter:site', content: value });
  }

  updateTwitterCreator(value: string): void {
    if (value) this.meta.updateTag({ name: 'twitter:creator', content: value });
  }
}
