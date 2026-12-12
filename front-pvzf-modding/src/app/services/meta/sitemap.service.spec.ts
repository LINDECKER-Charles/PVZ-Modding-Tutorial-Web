import { Routes } from '@angular/router';

import {
  buildRobotsTxt,
  buildSitemapIndexXml,
  buildSitemapXml,
  buildWebManifest,
  getContentSitemapEntries,
  getSitemapEntries,
  hubLastModified,
  localizedUrl,
  SitemapContentItem,
  SitemapEntry,
  splitSitemaps,
  toSitemapDate,
} from './sitemap.service';
import { DEFAULT_LANGUAGE, SUPPORTED_LANGUAGES } from '../../models/i18n/i18n.model';

const SITE = 'http://localhost:4200';

const routes: Routes = [
  {
    path: ':lang',
    children: [
      { path: '', data: { sitemap: { priority: 1, changeFrequency: 'daily' } } },
      { path: 'forum' },
      { path: 'login', data: { sitemap: { indexable: false } } },
      { path: 'topic/:slug' },
      { path: 'old', redirectTo: 'forum' },
      {
        path: 'tutorial',
        children: [{ path: 'blocks' }],
      },
    ],
  },
  { path: '**', redirectTo: '' },
];

describe('sitemap.service', () => {
  describe('localizedUrl', () => {
    it('racine (path vide) -> <site>/<lang>', () => {
      expect(localizedUrl('fr', '')).toBe(`${SITE}/fr`);
    });
    it('avec path -> <site>/<lang>/<path>', () => {
      expect(localizedUrl('fr', 'forum')).toBe(`${SITE}/fr/forum`);
    });
  });

  describe('getSitemapEntries', () => {
    const paths = (entries: SitemapEntry[]): string[] =>
      entries.filter((e) => e.language === 'fr').map((e) => e.url.replace(`${SITE}/fr`, '').replace(/^\//, ''));

    it('collecte les chemins indexables, descend dans :lang et les enfants', () => {
      const found = paths(getSitemapEntries(routes));
      expect(found).toContain('');
      expect(found).toContain('forum');
      expect(found).toContain('tutorial');
      expect(found).toContain('tutorial/blocks');
    });

    it('exclut indexable:false, redirectTo, params (:), wildcard', () => {
      const found = paths(getSitemapEntries(routes));
      expect(found).not.toContain('login');
      expect(found).not.toContain('old');
      expect(found.some((p) => p.includes(':') || p.includes('*'))).toBeFalse();
    });

    it('une entree par (route indexable x langue), avec alternates complets', () => {
      const entries = getSitemapEntries(routes);
      expect(entries.length).toBe(4 * SUPPORTED_LANGUAGES.length);

      const entry = entries[0];
      expect(entry.alternates.length).toBe(SUPPORTED_LANGUAGES.length + 1);
      expect(entry.alternates).toContain(
        jasmine.objectContaining({ hreflang: 'x-default', href: localizedUrl(DEFAULT_LANGUAGE, '') }),
      );
    });

    it('lastmod absent par defaut (jamais une date inventee), sinon celui du resolveur', () => {
      expect(getSitemapEntries(routes).every((e) => e.lastModified === undefined)).toBeTrue();

      const entries = getSitemapEntries(routes, (lang, path) =>
        lang === 'fr' && path === 'forum' ? '2026-03-01T10:00:00Z' : undefined,
      );
      expect(entries.find((e) => e.url === `${SITE}/fr/forum`)?.lastModified).toBe('2026-03-01T10:00:00Z');
      expect(entries.find((e) => e.url === `${SITE}/en/forum`)?.lastModified).toBeUndefined();
    });

    it('priorite racine = 1, autres = 0.5 par defaut', () => {
      const entries = getSitemapEntries(routes);
      expect(entries.find((e) => e.url === `${SITE}/fr`)?.priority).toBe(1);
      expect(entries.find((e) => e.url === `${SITE}/fr/forum`)?.priority).toBe(0.5);
    });

    it('urls uniques et langue renseignee', () => {
      const entries = getSitemapEntries(routes);
      const urls = entries.map((e) => e.url);
      expect(new Set(urls).size).toBe(urls.length);
      expect(entries.every((e) => e.url.startsWith(`${SITE}/${e.language}`))).toBeTrue();
    });
  });

  describe('toSitemapDate', () => {
    it('normalise en W3C UTC a la seconde ; invalide ou absent => undefined', () => {
      expect(toSitemapDate('2026-03-01T10:00:00.123456Z')).toBe('2026-03-01T10:00:00Z');
      expect(toSitemapDate('pas une date')).toBeUndefined();
      expect(toSitemapDate(null)).toBeUndefined();
    });
  });

  describe('hubLastModified', () => {
    const items: SitemapContentItem[] = [
      { type: 'topic', slug: 'a', language: 'fr', updatedAt: '2026-02-01T00:00:00Z' },
      { type: 'topic', slug: 'b', language: 'fr', updatedAt: '2026-04-01T00:00:00Z' },
      { type: 'topic', slug: 'c', language: 'en', updatedAt: '2026-05-01T00:00:00Z' },
      { type: 'lesson', slug: 'd', language: 'fr', updatedAt: '2026-06-01T00:00:00Z' },
    ];

    it('hub = contenu liste le plus recent, dans la langue de la page', () => {
      const resolve = hubLastModified(items);
      expect(resolve('fr', 'forum')).toBe('2026-04-01T00:00:00Z');
      expect(resolve('en', 'forum')).toBe('2026-05-01T00:00:00Z');
      expect(resolve('fr', 'tutorial')).toBe('2026-06-01T00:00:00Z');
    });

    it('page non hub ou hub vide => undefined', () => {
      const resolve = hubLastModified(items);
      expect(resolve('fr', 'about')).toBeUndefined();
      expect(resolve('ja', 'forum')).toBeUndefined();
    });
  });

  describe('getContentSitemapEntries', () => {
    const items: SitemapContentItem[] = [
      // Groupe traduit (slugs différents par langue).
      { type: 'module', slug: 'premiers-pas', language: 'fr', translationGroupId: 'g1', updatedAt: '2026-03-01T10:00:00Z' },
      { type: 'module', slug: 'getting-started', language: 'en', translationGroupId: 'g1', updatedAt: null },
      // Contenu solo (sans groupe).
      { type: 'topic', slug: 'mon-sujet', language: 'fr', translationGroupId: null },
    ];

    it('une URL par contenu, dans SA langue avec son slug réel', () => {
      const entries = getContentSitemapEntries(items);
      const urls = entries.map((e) => e.url);
      expect(urls).toContain(`${SITE}/fr/tutorial/module/premiers-pas`);
      expect(urls).toContain(`${SITE}/en/tutorial/module/getting-started`);
      expect(urls).toContain(`${SITE}/fr/forum/mon-sujet`);
      // Pas de substitution naïve du préfixe de langue.
      expect(urls).not.toContain(`${SITE}/en/tutorial/module/premiers-pas`);
      expect(entries.length).toBe(3);
    });

    it('alternates réciproques du groupe (slugs réels) + x-default vers la langue par défaut', () => {
      const entries = getContentSitemapEntries(items);
      const fr = entries.find((e) => e.url === `${SITE}/fr/tutorial/module/premiers-pas`)!;
      expect(fr.alternates).toContain(
        jasmine.objectContaining({ hreflang: 'fr', href: `${SITE}/fr/tutorial/module/premiers-pas` }),
      );
      expect(fr.alternates).toContain(
        jasmine.objectContaining({ hreflang: 'en', href: `${SITE}/en/tutorial/module/getting-started` }),
      );
      expect(fr.alternates).toContain(
        jasmine.objectContaining({ hreflang: 'x-default', href: `${SITE}/en/tutorial/module/getting-started` }),
      );
    });

    it('contenu sans traduction => aucun alternate', () => {
      const entries = getContentSitemapEntries(items);
      const solo = entries.find((e) => e.url === `${SITE}/fr/forum/mon-sujet`)!;
      expect(solo.alternates).toEqual([]);
    });

    it('lastmod = updatedAt réel, absent si inconnu', () => {
      const entries = getContentSitemapEntries(items);
      const fr = entries.find((e) => e.url === `${SITE}/fr/tutorial/module/premiers-pas`)!;
      const en = entries.find((e) => e.url === `${SITE}/en/tutorial/module/getting-started`)!;
      expect(fr.lastModified).toBe('2026-03-01T10:00:00Z');
      expect(en.lastModified).toBeUndefined();
    });

    it('langue hors registre ignorée, alias normalisé', () => {
      const entries = getContentSitemapEntries([
        { type: 'topic', slug: 'x', language: 'xx' },
        { type: 'topic', slug: 'y', language: 'zh' },
      ]);
      expect(entries.map((e) => e.url)).toEqual([`${SITE}/zh-Hans/forum/y`]);
    });

    it('déduplication des URLs identiques', () => {
      const entries = getContentSitemapEntries([...items, items[2]]);
      const urls = entries.map((e) => e.url);
      expect(new Set(urls).size).toBe(urls.length);
    });
  });

  describe('splitSitemaps', () => {
    const entry = (language: string, i: number, lastModified?: string): SitemapEntry => ({
      alternates: [],
      changeFrequency: 'weekly',
      language,
      ...(lastModified ? { lastModified } : {}),
      priority: 0.5,
      url: `${SITE}/${language}/forum/t-${i}`,
    });

    it('un sitemap par langue (ordre du registre), langues vides omises', () => {
      const files = splitSitemaps([entry('fr', 1), entry('en', 2), entry('fr', 3)]);
      expect(files.map((f) => f.name)).toEqual(['en-1', 'fr-1']);
      expect(files[1].entries.length).toBe(2);
    });

    it('decoupe au-dela du plafond et date chaque fichier par son lastmod le plus recent', () => {
      const files = splitSitemaps(
        [entry('en', 1, '2026-01-01T00:00:00Z'), entry('en', 2), entry('en', 3, '2026-05-01T00:00:00Z')],
        2,
      );
      expect(files.map((f) => f.name)).toEqual(['en-1', 'en-2']);
      expect(files[0].lastModified).toBe('2026-01-01T00:00:00Z');
      expect(files[1].lastModified).toBe('2026-05-01T00:00:00Z');
    });
  });

  describe('buildSitemapIndexXml', () => {
    it('liste les sitemaps enfants (URL absolue + lastmod connu)', () => {
      const xml = buildSitemapIndexXml([
        { name: 'en-1', entries: [], lastModified: '2026-05-01T00:00:00Z' },
        { name: 'zh-Hans-1', entries: [] },
      ]);
      expect(xml).toContain('<sitemapindex xmlns="http://www.sitemaps.org/schemas/sitemap/0.9">');
      expect(xml).toContain(`<loc>${SITE}/sitemaps/en-1.xml</loc>`);
      expect(xml).toContain('<lastmod>2026-05-01T00:00:00Z</lastmod>');
      expect(xml).toContain(`<loc>${SITE}/sitemaps/zh-Hans-1.xml</loc>`);
      expect(xml.match(/<lastmod>/g)?.length).toBe(1);
    });
  });

  describe('buildSitemapXml', () => {
    it('produit un urlset valide avec loc/lastmod/changefreq/priority et echappement XML', () => {
      const entries: SitemapEntry[] = [
        {
          url: 'http://x/a?b=1&c=2',
          alternates: [{ hreflang: 'fr', href: 'http://x/fr' }],
          changeFrequency: 'daily',
          language: 'fr',
          lastModified: '2026-01-01',
          priority: 0.5,
        },
      ];
      const xml = buildSitemapXml(entries);
      expect(xml).toContain('<?xml version="1.0" encoding="UTF-8"?>');
      expect(xml).toContain('<?xml-stylesheet type="text/css" href="/sitemap.css"?>');
      expect(xml).toContain('<urlset');
      expect(xml).toContain('<loc>http://x/a?b=1&amp;c=2</loc>');
      expect(xml).toContain('<changefreq>daily</changefreq>');
      expect(xml).toContain('<priority>0.5</priority>');
      expect(xml).toContain('hreflang="fr"');
      expect(xml).toContain('<lastmod>2026-01-01</lastmod>');
    });

    it('omet lastmod quand il est inconnu', () => {
      const xml = buildSitemapXml([
        { url: 'http://x/a', alternates: [], changeFrequency: 'weekly', language: 'en', priority: 0.5 },
      ]);
      expect(xml).not.toContain('<lastmod>');
    });
  });

  describe('buildRobotsTxt', () => {
    it('contient Allow et la ligne Sitemap', () => {
      const txt = buildRobotsTxt('http://x/sitemap.xml', true);
      expect(txt).toContain('User-agent: *');
      expect(txt).toContain('Allow: /');
      expect(txt).toContain('Sitemap: http://x/sitemap.xml');
    });

    it('exclut les sections privées (admin, messagerie, profil...)', () => {
      const txt = buildRobotsTxt('http://x/sitemap.xml', true);
      expect(txt).toContain('Disallow: /*/admin');
      expect(txt).toContain('Disallow: /*/messages');
      expect(txt).toContain('Disallow: /*/profil');
      expect(txt).toContain('Disallow: /*/donation/history');
    });

    it('laisse explorables les pages publiques noindex (directive lisible)', () => {
      const txt = buildRobotsTxt('http://x/sitemap.xml', true);
      expect(txt).not.toContain('Disallow: /*/login');
      expect(txt).not.toContain('Disallow: /*/search');
    });

    it('hors production : tout interdit, aucun sitemap annoncé', () => {
      const txt = buildRobotsTxt('http://x/sitemap.xml', false);
      expect(txt).toContain('Disallow: /\n');
      expect(txt).not.toContain('Allow: /');
      expect(txt).not.toContain('Sitemap:');
    });
  });

  describe('buildWebManifest', () => {
    it('JSON valide avec name et icones', () => {
      const manifest = JSON.parse(buildWebManifest('PVZF'));
      expect(manifest.name).toBe('PVZF');
      expect(manifest.short_name).toBe('PVZF');
      expect(manifest.icons.length).toBe(2);
      expect(manifest.display).toBe('standalone');
    });
  });
});
