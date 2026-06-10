import { Routes } from '@angular/router';

import {
  buildRobotsTxt,
  buildSeoHead,
  buildSitemapXml,
  buildWebManifest,
  getContentSitemapEntries,
  getIndexablePaths,
  getSitemapEntries,
  localizedUrl,
  SitemapContentItem,
  SitemapEntry,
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

  describe('getIndexablePaths', () => {
    it('collecte les chemins neutres indexables, descend dans :lang et les enfants', () => {
      const paths = getIndexablePaths(routes);
      expect(paths).toContain('');
      expect(paths).toContain('forum');
      expect(paths).toContain('tutorial');
      expect(paths).toContain('tutorial/blocks');
    });

    it('exclut indexable:false, redirectTo, params (:), wildcard', () => {
      const paths = getIndexablePaths(routes);
      expect(paths).not.toContain('login');
      expect(paths).not.toContain('old');
      expect(paths.some((p) => p.includes(':'))).toBeFalse();
      expect(paths.some((p) => p.includes('*'))).toBeFalse();
    });
  });

  describe('buildSeoHead', () => {
    it('chemin indexable -> canonical + hreflang (toutes langues + x-default)', () => {
      const head = buildSeoHead(routes, 'fr', 'forum');
      expect(head).toContain(`rel="canonical" href="${SITE}/fr/forum"`);
      for (const lang of SUPPORTED_LANGUAGES) {
        expect(head).toContain(`hreflang="${lang}" href="${SITE}/${lang}/forum"`);
      }
      expect(head).toContain(`hreflang="x-default" href="${SITE}/${DEFAULT_LANGUAGE}/forum"`);
    });

    it('chemin non indexable -> chaine vide', () => {
      expect(buildSeoHead(routes, 'fr', 'login')).toBe('');
    });
  });

  describe('getSitemapEntries', () => {
    it('une entree par (route indexable x langue), avec alternates complets', () => {
      const entries = getSitemapEntries(routes, '2026-01-01');
      const indexableCount = getIndexablePaths(routes).length;
      expect(entries.length).toBe(indexableCount * SUPPORTED_LANGUAGES.length);

      const entry = entries[0];
      expect(entry.lastModified).toBe('2026-01-01');
      // alternates = toutes langues + x-default
      expect(entry.alternates.length).toBe(SUPPORTED_LANGUAGES.length + 1);
      expect(entry.alternates.some((a) => a.hreflang === 'x-default')).toBeTrue();
    });

    it('priorite racine = 1, autres = 0.5 par defaut', () => {
      const entries = getSitemapEntries(routes, '2026-01-01');
      const root = entries.find((e) => e.url === `${SITE}/fr`);
      const forum = entries.find((e) => e.url === `${SITE}/fr/forum`);
      expect(root?.priority).toBe(1);
      expect(forum?.priority).toBe(0.5);
    });

    it('urls uniques (deduplication via Set)', () => {
      const urls = getSitemapEntries(routes, '2026-01-01').map((e) => e.url);
      expect(new Set(urls).size).toBe(urls.length);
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
      const entries = getContentSitemapEntries(items, '2026-01-01');
      const urls = entries.map((e) => e.url);
      expect(urls).toContain(`${SITE}/fr/tutorial/module/premiers-pas`);
      expect(urls).toContain(`${SITE}/en/tutorial/module/getting-started`);
      expect(urls).toContain(`${SITE}/fr/forum/mon-sujet`);
      // Pas de substitution naïve du préfixe de langue.
      expect(urls).not.toContain(`${SITE}/en/tutorial/module/premiers-pas`);
      expect(entries.length).toBe(3);
    });

    it('alternates réciproques du groupe (slugs réels) + x-default vers la langue par défaut', () => {
      const entries = getContentSitemapEntries(items, '2026-01-01');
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
      const entries = getContentSitemapEntries(items, '2026-01-01');
      const solo = entries.find((e) => e.url === `${SITE}/fr/forum/mon-sujet`)!;
      expect(solo.alternates).toEqual([]);
    });

    it('lastmod = date de updatedAt, repli sur la date fournie', () => {
      const entries = getContentSitemapEntries(items, '2026-01-01');
      const fr = entries.find((e) => e.url === `${SITE}/fr/tutorial/module/premiers-pas`)!;
      const en = entries.find((e) => e.url === `${SITE}/en/tutorial/module/getting-started`)!;
      expect(fr.lastModified).toBe('2026-03-01');
      expect(en.lastModified).toBe('2026-01-01');
    });

    it('déduplication des URLs identiques', () => {
      const entries = getContentSitemapEntries([...items, items[2]], '2026-01-01');
      const urls = entries.map((e) => e.url);
      expect(new Set(urls).size).toBe(urls.length);
    });
  });

  describe('buildSitemapXml', () => {
    it('produit un urlset valide avec loc/lastmod/changefreq/priority et echappement XML', () => {
      const entries: SitemapEntry[] = [
        {
          url: 'http://x/a?b=1&c=2',
          alternates: [{ hreflang: 'fr', href: 'http://x/fr' }],
          changeFrequency: 'daily',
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
    });
  });

  describe('buildRobotsTxt', () => {
    it('contient Allow et la ligne Sitemap', () => {
      const txt = buildRobotsTxt('http://x/sitemap.xml');
      expect(txt).toContain('User-agent: *');
      expect(txt).toContain('Allow: /');
      expect(txt).toContain('Sitemap: http://x/sitemap.xml');
    });

    it('exclut les sections privées (admin, messagerie, profil...)', () => {
      const txt = buildRobotsTxt('http://x/sitemap.xml');
      expect(txt).toContain('Disallow: /*/admin');
      expect(txt).toContain('Disallow: /*/messages');
      expect(txt).toContain('Disallow: /*/profil');
      expect(txt).toContain('Disallow: /*/donation/history');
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
