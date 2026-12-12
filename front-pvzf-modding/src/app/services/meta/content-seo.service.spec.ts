import { TestBed } from '@angular/core/testing';
import { RESPONSE_INIT } from '@angular/core';
import { TranslateModule, TranslateService } from '@ngx-translate/core';

import {
  absoluteImageUrl,
  contentAlternates,
  contentCanonicalUrl,
  ContentSeoInput,
  ContentSeoService,
  firstMarkdownImage,
  ogLocale,
  toMetaDescription,
} from './content-seo.service';
import { MetaService } from './meta.service';

const SITE = 'http://localhost:4200';

describe('content-seo helpers', () => {
  describe('ogLocale', () => {
    it('mappe chaque langue supportée vers une locale OG ll_CC', () => {
      expect(ogLocale('zh-Hans')).toBe('zh_CN');
      expect(ogLocale('ja')).toBe('ja_JP');
      expect(ogLocale('uk')).toBe('uk_UA');
    });

    it('langue inconnue => locale de la langue par défaut', () => {
      expect(ogLocale('xx')).toBe('en_US');
    });
  });

  describe('contentCanonicalUrl', () => {
    it('construit <site>/<langue du contenu>/<base>/<slug réel>', () => {
      expect(contentCanonicalUrl('tutorial/lecon', { language: 'ja', slug: 'hajimete-no-mod' }))
        .toBe(`${SITE}/ja/tutorial/lecon/hajimete-no-mod`);
    });
  });

  describe('contentAlternates', () => {
    it('contenu sans traduction => aucune balise (pas d alternate fabriqué)', () => {
      expect(contentAlternates('forum', { language: 'fr', slug: 'mon-sujet' })).toEqual([]);
    });

    it('groupe traduit => alternates réciproques avec les VRAIS slugs par langue', () => {
      const alternates = contentAlternates(
        'tutorial/module',
        { language: 'fr', slug: 'premiers-pas' },
        [{ language: 'en', slug: 'getting-started' }],
      );

      // Réciproque : inclut la page elle-même + la variante anglaise + x-default.
      expect(alternates).toContain(
        jasmine.objectContaining({ hreflang: 'fr', href: `${SITE}/fr/tutorial/module/premiers-pas` }),
      );
      expect(alternates).toContain(
        jasmine.objectContaining({ hreflang: 'en', href: `${SITE}/en/tutorial/module/getting-started` }),
      );
      // Aucune substitution naïve du préfixe : pas de /en/.../premiers-pas.
      expect(alternates.some((a) => a.href === `${SITE}/en/tutorial/module/premiers-pas`)).toBeFalse();
    });

    it('x-default pointe la version en langue par défaut quand elle existe', () => {
      const alternates = contentAlternates(
        'forum',
        { language: 'fr', slug: 'sujet-fr' },
        [{ language: 'en', slug: 'topic-en' }],
      );
      const xDefault = alternates.find((a) => a.hreflang === 'x-default');
      expect(xDefault?.href).toBe(`${SITE}/en/forum/topic-en`);
    });

    it('pas de x-default si aucune variante en langue par défaut', () => {
      const alternates = contentAlternates(
        'forum',
        { language: 'fr', slug: 'sujet-fr' },
        [{ language: 'ja', slug: 'topikku-ja' }],
      );
      expect(alternates.length).toBe(2);
      expect(alternates.some((a) => a.hreflang === 'x-default')).toBeFalse();
    });

    it('doublon de langue => la page elle-même prime', () => {
      const alternates = contentAlternates(
        'forum',
        { language: 'fr', slug: 'self' },
        [{ language: 'fr', slug: 'doublon' }, { language: 'en', slug: 'topic-en' }],
      );
      const fr = alternates.find((a) => a.hreflang === 'fr');
      expect(fr?.href).toBe(`${SITE}/fr/forum/self`);
    });
  });

  describe('toMetaDescription', () => {
    it('null/vide => chaine vide', () => {
      expect(toMetaDescription(null)).toBe('');
      expect(toMetaDescription('')).toBe('');
    });

    it('nettoie le markdown (code, images, liens, emphase, espaces)', () => {
      const raw = '# Titre\n\nDu **texte** avec [un lien](https://x) et `du code`.\n\n```cs\nvar x = 1;\n```\n\n![alt](img.png)';
      const out = toMetaDescription(raw);
      expect(out).not.toContain('#');
      expect(out).not.toContain('](');
      expect(out).not.toContain('```');
      expect(out).toContain('un lien');
      expect(out).toContain('du code');
    });

    it('tronque à ~160 caractères avec ellipse', () => {
      const out = toMetaDescription('a'.repeat(400));
      expect(out.length).toBeLessThanOrEqual(160);
      expect(out.endsWith('…')).toBeTrue();
    });
  });
});

describe('content-seo images', () => {
  it('absoluteImageUrl : https tel quel, chemins du site prefixes, le reste refuse', () => {
    expect(absoluteImageUrl('https://cdn.example/a.webp')).toBe('https://cdn.example/a.webp');
    expect(absoluteImageUrl('/uploads/a.webp')).toBe(`${SITE}/uploads/a.webp`);
    expect(absoluteImageUrl('uploads/a.webp')).toBe(`${SITE}/uploads/a.webp`);
    expect(absoluteImageUrl('http://insecure/a.png')).toBeNull();
    expect(absoluteImageUrl('data:image/png;base64,AAAA')).toBeNull();
    expect(absoluteImageUrl('//other-host/a.png')).toBeNull();
    expect(absoluteImageUrl('  ')).toBeNull();
  });

  it('firstMarkdownImage : premiere image exploitable avec son alt', () => {
    const md = 'Texte ![](data:image/png;base64,AA) puis ![Capture du menu](uploads/menu.webp "titre")';
    expect(firstMarkdownImage(md)).toEqual({ url: `${SITE}/uploads/menu.webp`, alt: 'Capture du menu' });
    expect(firstMarkdownImage('aucune image')).toBeNull();
    expect(firstMarkdownImage(null)).toBeNull();
  });
});

describe('ContentSeoService', () => {
  let service: ContentSeoService;
  let metaService: jasmine.SpyObj<MetaService>;
  let responseInit: ResponseInit;

  const baseInput: ContentSeoInput = {
    kind: 'lesson',
    basePath: 'tutorial/lecon',
    slug: 'hajimete-no-mod',
    language: 'ja',
    title: '初めてのMOD',
    description: 'BepInEx の最初のプラグイン。',
    translations: [{ language: 'en', slug: 'your-first-mod' }],
    indexable: true,
    authorName: 'Charles',
    createdAt: '2026-01-01T00:00:00Z',
    updatedAt: '2026-02-01T00:00:00Z',
    breadcrumbSectionKey: 'nav.tutorial',
    breadcrumbSectionPath: 'tutorial',
  };

  beforeEach(() => {
    metaService = jasmine.createSpyObj<MetaService>('MetaService', [
      'updateTitle',
      'updateDescription',
      'updateCanonical',
      'updateRobots',
      'updateAlternates',
      'updateOgTitle',
      'updateOgDescription',
      'updateOgUrl',
      'updateShareImage',
      'updateOgType',
      'updateOgLocale',
      'updateOgLocaleAlternates',
      'updateTwitterTitle',
      'updateTwitterDescription',
      'removeCanonical',
      'setJsonLd',
      'clearJsonLd',
    ]);
    responseInit = { status: 200 };

    TestBed.configureTestingModule({
      imports: [TranslateModule.forRoot()],
      providers: [
        { provide: MetaService, useValue: metaService },
        { provide: RESPONSE_INIT, useValue: responseInit },
      ],
    });

    const translate = TestBed.inject(TranslateService);
    translate.setTranslation('en', {
      nav: { home: 'Home', tutorial: 'Curriculum' },
      seo: { default: { description: 'Default description.' } },
    });
    translate.use('en');

    service = TestBed.inject(ContentSeoService);
  });

  it('canonical et og:url = langue du CONTENU + slug réel', () => {
    service.apply(baseInput);
    const expected = `${SITE}/ja/tutorial/lecon/hajimete-no-mod`;
    expect(metaService.updateCanonical).toHaveBeenCalledWith(expected);
    expect(metaService.updateOgUrl).toHaveBeenCalledWith(expected);
  });

  it('hreflang réciproques via le groupe de traductions (slugs réels)', () => {
    service.apply(baseInput);
    const alternates = metaService.updateAlternates.calls.mostRecent().args[0];
    expect(alternates).toContain(
      jasmine.objectContaining({ hreflang: 'ja', href: `${SITE}/ja/tutorial/lecon/hajimete-no-mod` }),
    );
    expect(alternates).toContain(
      jasmine.objectContaining({ hreflang: 'en', href: `${SITE}/en/tutorial/lecon/your-first-mod` }),
    );
    expect(alternates).toContain(
      jasmine.objectContaining({ hreflang: 'x-default', href: `${SITE}/en/tutorial/lecon/your-first-mod` }),
    );
  });

  it('og:locale = langue du contenu, alternates = locales des traductions', () => {
    service.apply(baseInput);
    expect(metaService.updateOgLocale).toHaveBeenCalledWith('ja_JP');
    expect(metaService.updateOgLocaleAlternates).toHaveBeenCalledWith(['en_US']);
  });

  it('titre suffixé du nom du site, image par défaut sans image de contenu', () => {
    service.apply(baseInput);
    const title = metaService.updateTitle.calls.mostRecent().args[0];
    expect(title).toContain('初めてのMOD');
    expect(metaService.updateTwitterTitle).toHaveBeenCalledWith(title);
    expect(metaService.updateShareImage).toHaveBeenCalledWith(null);
  });

  it('image de contenu => partage + JSON-LD, alt de repli = titre', () => {
    service.apply({ ...baseInput, image: { url: `${SITE}/uploads/a.webp` } });
    expect(metaService.updateShareImage).toHaveBeenCalledWith({
      url: `${SITE}/uploads/a.webp`,
      alt: '初めてのMOD',
    });
    const jsonLd = metaService.setJsonLd.calls
      .allArgs()
      .find(([id]) => id === 'content')?.[1] as Record<string, unknown>;
    expect(jsonLd['image']).toBe(`${SITE}/uploads/a.webp`);
  });

  it('JSON-LD TechArticle avec inLanguage pour un mini-cours', () => {
    service.apply(baseInput);
    const jsonLd = metaService.setJsonLd.calls
      .allArgs()
      .find(([id]) => id === 'content')?.[1] as Record<string, unknown>;
    expect(jsonLd['@type']).toBe('TechArticle');
    expect(jsonLd['inLanguage']).toBe('ja');
    expect(jsonLd['headline']).toBe('初めてのMOD');
    expect((jsonLd['author'] as Record<string, unknown>)['name']).toBe('Charles');
    expect(jsonLd['datePublished']).toBe('2026-01-01T00:00:00Z');
    expect(jsonLd['dateModified']).toBe('2026-02-01T00:00:00Z');
    expect(jsonLd['publisher']).toEqual({ '@id': `${SITE}/#organization` });
  });

  it('mini-cours : isPartOf référence le Course du module par @id', () => {
    service.apply({ ...baseInput, moduleSlug: 'bases' });
    const jsonLd = metaService.setJsonLd.calls
      .allArgs()
      .find(([id]) => id === 'content')?.[1] as Record<string, unknown>;
    expect(jsonLd['isPartOf']).toEqual({ '@id': `${SITE}/ja/tutorial/module/bases#course` });
  });

  it('module : Course avec @id, description et organisation fournisseur', () => {
    service.apply({ ...baseInput, kind: 'module', basePath: 'tutorial/module', slug: 'bases' });
    const jsonLd = metaService.setJsonLd.calls
      .allArgs()
      .find(([id]) => id === 'content')?.[1] as Record<string, unknown>;
    expect(jsonLd['@type']).toBe('Course');
    expect(jsonLd['@id']).toBe(`${SITE}/ja/tutorial/module/bases#course`);
    expect(jsonLd['description']).toBe('BepInEx の最初のプラグイン。');
    expect((jsonLd['provider'] as Record<string, unknown>)['@type']).toBe('Organization');
  });

  it('JSON-LD DiscussionForumPosting pour un sujet (texte complet, auteur, vues)', () => {
    service.apply({
      ...baseInput,
      kind: 'topic',
      basePath: 'forum',
      body: '## Titre\n\nUn **corps** complet bien plus long que la description.',
      authorSlug: 'charles',
      viewCount: 42,
    });
    const jsonLd = metaService.setJsonLd.calls
      .allArgs()
      .filter(([id]) => id === 'content')
      .pop()?.[1] as Record<string, unknown>;
    expect(jsonLd['@type']).toBe('DiscussionForumPosting');
    expect(jsonLd['inLanguage']).toBe('ja');
    expect(jsonLd['headline']).toBe('初めてのMOD');
    expect(jsonLd['text']).toBe('Titre Un corps complet bien plus long que la description.');
    expect(jsonLd['datePublished']).toBe('2026-01-01T00:00:00Z');
    expect(jsonLd['author']).toEqual({
      '@type': 'Person',
      name: 'Charles',
      url: `${SITE}/ja/profil/charles`,
    });
    expect((jsonLd['interactionStatistic'] as Record<string, unknown>)['userInteractionCount']).toBe(42);
  });

  it('JSON-LD BreadcrumbList en 3 niveaux dans la langue du contenu', () => {
    service.apply(baseInput);
    const breadcrumb = metaService.setJsonLd.calls
      .allArgs()
      .find(([id]) => id === 'breadcrumb')?.[1] as Record<string, unknown>;
    expect(breadcrumb['@type']).toBe('BreadcrumbList');
    const items = breadcrumb['itemListElement'] as Record<string, unknown>[];
    expect(items.length).toBe(3);
    expect(items[0]['item']).toBe(`${SITE}/ja`);
    expect(items[1]['item']).toBe(`${SITE}/ja/tutorial`);
    expect(items[2]['item']).toBe(`${SITE}/ja/tutorial/lecon/hajimete-no-mod`);
  });

  it('contenu non indexable => noindex, pas d alternates, pas de JSON-LD', () => {
    service.apply({ ...baseInput, indexable: false });
    expect(metaService.updateRobots).toHaveBeenCalledWith('noindex, nofollow');
    expect(metaService.updateAlternates).toHaveBeenCalledWith([]);
    expect(metaService.updateOgLocaleAlternates).toHaveBeenCalledWith([]);
    expect(metaService.setJsonLd).toHaveBeenCalledWith('content', null);
    expect(metaService.setJsonLd).toHaveBeenCalledWith('breadcrumb', null);
  });

  it('description absente => repli sur seo.default.description', () => {
    service.apply({ ...baseInput, description: null });
    expect(metaService.updateDescription).toHaveBeenCalledWith('Default description.');
  });

  it('applyNotFound => statut 404 côté serveur, noindex, purge canonical/alternates/JSON-LD', () => {
    service.applyNotFound();
    expect(responseInit.status).toBe(404);
    expect(metaService.updateRobots).toHaveBeenCalledWith('noindex, nofollow');
    expect(metaService.removeCanonical).toHaveBeenCalled();
    expect(metaService.updateAlternates).toHaveBeenCalledWith([]);
    expect(metaService.clearJsonLd).toHaveBeenCalled();
  });

  it('applyUnavailable => statut 503 côté serveur et noindex', () => {
    service.applyUnavailable();
    expect(responseInit.status).toBe(503);
    expect(metaService.updateRobots).toHaveBeenCalledWith('noindex, nofollow');
  });
});
