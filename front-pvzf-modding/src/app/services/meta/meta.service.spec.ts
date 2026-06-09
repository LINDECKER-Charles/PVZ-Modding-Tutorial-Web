import { TestBed } from '@angular/core/testing';
import { DOCUMENT } from '@angular/common';
import { Meta, Title } from '@angular/platform-browser';

import { MetaService } from './meta.service';

describe('MetaService', () => {
  let service: MetaService;
  let meta: Meta;
  let title: Title;
  let doc: Document;

  beforeEach(() => {
    TestBed.configureTestingModule({});
    service = TestBed.inject(MetaService);
    meta = TestBed.inject(Meta);
    title = TestBed.inject(Title);
    doc = TestBed.inject(DOCUMENT);
  });

  afterEach(() => {
    doc.querySelectorAll("link[rel='canonical'], link[rel='alternate'][data-managed-hreflang]")
      .forEach((n) => n.remove());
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

  it('balises Twitter', () => {
    const spy = spyOn(meta, 'updateTag');
    service.updateTwitterTitle('t');
    service.updateTwitterDescription('d');
    service.updateTwitterCard('summary');
    service.updateTwitterImage('i');
    expect(spy).toHaveBeenCalledWith({ name: 'twitter:card', content: 'summary' });
    expect(spy).toHaveBeenCalledWith({ name: 'twitter:image', content: 'i' });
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
