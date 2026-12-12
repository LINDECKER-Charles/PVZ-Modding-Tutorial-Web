import { TestBed } from '@angular/core/testing';
import { DOCUMENT } from '@angular/common';
import { Meta, Title } from '@angular/platform-browser';

import { MetaService } from './meta.service';
import { SEO_INDEXABLE } from '../../site.config';

const SITE = 'http://localhost:4200';

describe('MetaService', () => {
  let service: MetaService;
  let meta: Meta;
  let title: Title;
  let doc: Document;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [{ provide: SEO_INDEXABLE, useValue: true }] });
    service = TestBed.inject(MetaService);
    meta = TestBed.inject(Meta);
    title = TestBed.inject(Title);
    doc = TestBed.inject(DOCUMENT);
  });

  afterEach(() => {
    doc.querySelectorAll(
      "link[rel='canonical'], link[rel='alternate'][data-managed-hreflang], " +
      "meta[property='og:locale:alternate'], script[data-seo-jsonld]",
    ).forEach((n) => n.remove());
  });

  it('should be created', () => {
    expect(service).toBeTruthy();
  });

  it('updateTitle pose le titre', () => {
    const spy = spyOn(title, 'setTitle');
    service.updateTitle('Hello');
    expect(spy).toHaveBeenCalledWith('Hello');
  });

  it('updateDescription / Robots posent les meta name', () => {
    const spy = spyOn(meta, 'updateTag');
    service.updateDescription('desc');
    service.updateRobots('noindex, nofollow');
    expect(spy).toHaveBeenCalledWith({ name: 'description', content: 'desc' });
    expect(spy).toHaveBeenCalledWith({ name: 'robots', content: 'noindex, nofollow' });
  });

  it('balises Open Graph', () => {
    const spy = spyOn(meta, 'updateTag');
    service.updateOgTitle('t');
    service.updateOgDescription('d');
    service.updateOgUrl('u');
    service.updateOgImage('i');
    service.updateOgType('article');
    expect(spy).toHaveBeenCalledWith({ property: 'og:title', content: 't' });
    expect(spy).toHaveBeenCalledWith({ property: 'og:url', content: 'u' });
    expect(spy).toHaveBeenCalledWith({ property: 'og:image', content: 'i' });
    expect(spy).toHaveBeenCalledWith({ property: 'og:type', content: 'article' });
  });

  it('updateRobots : directive demandée transmise sur un site indexable', () => {
    const spy = spyOn(meta, 'updateTag');
    service.updateRobots('index, follow');
    expect(spy).toHaveBeenCalledWith({ name: 'robots', content: 'index, follow' });
  });

  it('updateShareImage : image de contenu => carte large, sans dimensions', () => {
    const spy = spyOn(meta, 'updateTag');
    const removed = spyOn(meta, 'removeTag');
    service.updateShareImage({ url: 'https://x/a.webp', alt: 'Capture' });
    expect(spy).toHaveBeenCalledWith({ property: 'og:image', content: 'https://x/a.webp' });
    expect(spy).toHaveBeenCalledWith({ property: 'og:image:alt', content: 'Capture' });
    expect(spy).toHaveBeenCalledWith({ name: 'twitter:card', content: 'summary_large_image' });
    expect(spy).toHaveBeenCalledWith({ name: 'twitter:image:alt', content: 'Capture' });
    expect(removed).toHaveBeenCalledWith("property='og:image:width'");
  });

  it('updateShareImage : à défaut, logo carré du site => carte summary avec dimensions', () => {
    const spy = spyOn(meta, 'updateTag');
    service.updateShareImage(null);
    expect(spy).toHaveBeenCalledWith({
      property: 'og:image',
      content: `${SITE}/assets/pvzf/fusion-logo.png`,
    });
    expect(spy).toHaveBeenCalledWith({ property: 'og:image:width', content: '1254' });
    expect(spy).toHaveBeenCalledWith({ name: 'twitter:card', content: 'summary' });
  });

  it('removeCanonical retire le canonical et og:url', () => {
    service.updateCanonical('https://x/a');
    service.updateOgUrl('https://x/a');
    service.removeCanonical();
    expect(doc.querySelector("link[rel='canonical']")).toBeNull();
    expect(meta.getTag("property='og:url'")).toBeNull();
  });

  it('balises Twitter', () => {
    const spy = spyOn(meta, 'updateTag');
    service.updateTwitterTitle('t');
    service.updateTwitterDescription('d');
    service.updateTwitterCard('summary');
    service.updateTwitterImage('i');
    expect(spy).toHaveBeenCalledWith({ name: 'twitter:card', content: 'summary' });
    expect(spy).toHaveBeenCalledWith({ name: 'twitter:image', content: 'i' });
  });

  it('updateOgLocale pose og:locale', () => {
    const spy = spyOn(meta, 'updateTag');
    service.updateOgLocale('zh_CN');
    expect(spy).toHaveBeenCalledWith({ property: 'og:locale', content: 'zh_CN' });
  });

  describe('updateOgLocaleAlternates', () => {
    it('émet une balise par locale alternative', () => {
      service.updateOgLocaleAlternates(['fr_FR', 'ja_JP']);
      const tags = doc.querySelectorAll("meta[property='og:locale:alternate']");
      expect(tags.length).toBe(2);
      expect(tags[0].getAttribute('content')).toBe('fr_FR');
      expect(tags[1].getAttribute('content')).toBe('ja_JP');
    });

    it('purge les anciennes avant de réémettre', () => {
      service.updateOgLocaleAlternates(['fr_FR', 'ja_JP']);
      service.updateOgLocaleAlternates(['ko_KR']);
      const tags = doc.querySelectorAll("meta[property='og:locale:alternate']");
      expect(tags.length).toBe(1);
      expect(tags[0].getAttribute('content')).toBe('ko_KR');
    });

    it('liste vide => purge complète', () => {
      service.updateOgLocaleAlternates(['fr_FR']);
      service.updateOgLocaleAlternates([]);
      expect(doc.querySelectorAll("meta[property='og:locale:alternate']").length).toBe(0);
    });
  });

  describe('setJsonLd / clearJsonLd', () => {
    it('pose un script ld+json identifié avec le contenu sérialisé', () => {
      service.setJsonLd('content', { '@type': 'TechArticle', inLanguage: 'ja' });
      const script = doc.querySelector("script[data-seo-jsonld='content']");
      expect(script).not.toBeNull();
      expect(script!.getAttribute('type')).toBe('application/ld+json');
      const parsed = JSON.parse(script!.textContent ?? '');
      expect(parsed['@type']).toBe('TechArticle');
      expect(parsed.inLanguage).toBe('ja');
    });

    it('remplace le script de même id (pas de doublon)', () => {
      service.setJsonLd('content', { a: 1 });
      service.setJsonLd('content', { a: 2 });
      const scripts = doc.querySelectorAll("script[data-seo-jsonld='content']");
      expect(scripts.length).toBe(1);
      expect(JSON.parse(scripts[0].textContent ?? '').a).toBe(2);
    });

    it('data null => suppression du script', () => {
      service.setJsonLd('content', { a: 1 });
      service.setJsonLd('content', null);
      expect(doc.querySelector("script[data-seo-jsonld='content']")).toBeNull();
    });

    it('échappe < pour neutraliser toute fermeture de balise', () => {
      service.setJsonLd('content', { name: '</script><script>alert(1)' });
      const script = doc.querySelector("script[data-seo-jsonld='content']");
      expect(script!.textContent).not.toContain('</script>');
      expect(script!.textContent).toContain('\\u003c');
    });

    it('clearJsonLd purge tous les scripts gérés', () => {
      service.setJsonLd('content', { a: 1 });
      service.setJsonLd('breadcrumb', { b: 2 });
      service.clearJsonLd();
      expect(doc.querySelectorAll('script[data-seo-jsonld]').length).toBe(0);
    });
  });

  describe('updateCanonical', () => {
    it('crée le link canonical s il n existe pas', () => {
      service.updateCanonical('https://x/a');
      const link = doc.querySelector<HTMLLinkElement>("link[rel='canonical']");
      expect(link).not.toBeNull();
      expect(link!.getAttribute('href')).toBe('https://x/a');
    });

    it('réutilise le link existant', () => {
      service.updateCanonical('https://x/a');
      service.updateCanonical('https://x/b');
      const links = doc.querySelectorAll("link[rel='canonical']");
      expect(links.length).toBe(1);
      expect(links[0].getAttribute('href')).toBe('https://x/b');
    });
  });

  describe('updateAlternates', () => {
    it('émet un link par alternate avec le marqueur géré', () => {
      service.updateAlternates([
        { hreflang: 'en', href: 'https://x/en' },
        { hreflang: 'fr', href: 'https://x/fr' },
      ]);
      const links = doc.querySelectorAll("link[rel='alternate'][data-managed-hreflang]");
      expect(links.length).toBe(2);
      expect(links[0].getAttribute('hreflang')).toBe('en');
    });

    it('purge les anciens avant de réémettre', () => {
      service.updateAlternates([{ hreflang: 'en', href: 'https://x/en' }]);
      service.updateAlternates([{ hreflang: 'fr', href: 'https://x/fr' }]);
      const links = doc.querySelectorAll("link[rel='alternate'][data-managed-hreflang]");
      expect(links.length).toBe(1);
      expect(links[0].getAttribute('hreflang')).toBe('fr');
    });

    it('liste vide => purge complète', () => {
      service.updateAlternates([{ hreflang: 'en', href: 'https://x/en' }]);
      service.updateAlternates([]);
      expect(doc.querySelectorAll("link[rel='alternate'][data-managed-hreflang]").length).toBe(0);
    });
  });
});

describe('MetaService (site non indexable : staging, local)', () => {
  it('force noindex quelle que soit la directive demandée', () => {
    TestBed.configureTestingModule({ providers: [{ provide: SEO_INDEXABLE, useValue: false }] });
    const service = TestBed.inject(MetaService);
    const spy = spyOn(TestBed.inject(Meta), 'updateTag');
    service.updateRobots('index, follow');
    expect(spy).toHaveBeenCalledWith({ name: 'robots', content: 'noindex, nofollow' });
  });
});
