import { DOCUMENT, inject, Injectable } from '@angular/core';
import { Meta, Title } from '@angular/platform-browser';

@Injectable({
  providedIn: 'root',
})
export class MetaService {
  private readonly meta = inject(Meta);
  private readonly title = inject(Title);
  private readonly document = inject(DOCUMENT);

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
    this.meta.updateTag({ name: 'robots', content: value });
  }

  updateOgTitle(value: string): void {
    this.meta.updateTag({ property: 'og:title', content: value });
  }

  updateOgDescription(value: string): void {
    this.meta.updateTag({ property: 'og:description', content: value });
  }

  updateOgUrl(value: string): void {
    this.meta.updateTag({ property: 'og:url', content: value });
  }

  updateOgImage(value: string): void {
    this.meta.updateTag({ property: 'og:image', content: value });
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
  }

  updateTwitterImage(value: string): void {
    this.meta.updateTag({ name: 'twitter:image', content: value });
  }
}
