import {
  canonicalLocalizedPath,
  isClientRenderedShell,
  robotsHeaderFor,
  robotsMetaContent,
  stampHtmlRoot,
} from './seo-http';

const SSR_PAGE = (robots: string): string =>
  `<html lang="en" ng-server-context="ssr"><head><meta name="robots" content="${robots}"></head></html>`;
const CLIENT_SHELL = '<html lang="en"><head></head><body><app-root></app-root></body></html>';

describe('seo-http', () => {
  describe('canonicalLocalizedPath', () => {
    it('déjà canonique ou hors préfixe de langue => null', () => {
      expect(canonicalLocalizedPath('/en/forum')).toBeNull();
      expect(canonicalLocalizedPath('/zh-Hans')).toBeNull();
      expect(canonicalLocalizedPath('/forum/')).toBeNull();
      expect(canonicalLocalizedPath('/')).toBeNull();
    });

    it('casse et alias de langue normalisés', () => {
      expect(canonicalLocalizedPath('/EN/forum')).toBe('/en/forum');
      expect(canonicalLocalizedPath('/zh/forum')).toBe('/zh-Hans/forum');
    });

    it('slash final et slashs doublés retirés, en une seule étape', () => {
      expect(canonicalLocalizedPath('/en/')).toBe('/en');
      expect(canonicalLocalizedPath('/Fr//forum/')).toBe('/fr/forum');
    });

    it('casse du reste du chemin conservée (slugs)', () => {
      expect(canonicalLocalizedPath('/en/forum/My-Topic')).toBeNull();
    });
  });

  describe('robotsMetaContent', () => {
    it('lit la directive quel que soit l ordre des attributs', () => {
      expect(robotsMetaContent(SSR_PAGE('noindex, nofollow'))).toBe('noindex, nofollow');
      expect(robotsMetaContent('<meta content="index, follow" name="robots">')).toBe('index, follow');
      expect(robotsMetaContent('<meta name="description" content="x">')).toBeNull();
    });
  });

  describe('robotsHeaderFor', () => {
    it('site non indexable => noindex partout', () => {
      expect(robotsHeaderFor(SSR_PAGE('index, follow'), false)).toBe('noindex, nofollow');
    });

    it('coquille client (espace privé) => noindex', () => {
      expect(isClientRenderedShell(CLIENT_SHELL)).toBeTrue();
      expect(robotsHeaderFor(CLIENT_SHELL, true)).toBe('noindex, nofollow');
    });

    it('page rendue : miroir d une meta noindex, rien pour une page indexable', () => {
      expect(isClientRenderedShell(SSR_PAGE('index, follow'))).toBeFalse();
      expect(robotsHeaderFor(SSR_PAGE('noindex, nofollow'), true)).toBe('noindex, nofollow');
      expect(robotsHeaderFor(SSR_PAGE('index, follow'), true)).toBeNull();
    });
  });

  describe('stampHtmlRoot', () => {
    it('remplace lang/dir et transmet l indexabilité sans dupliquer les attributs', () => {
      const html = stampHtmlRoot('<html lang="en" dir="ltr" data-seo-indexable="false" class="x"><head>', 'fr', true);
      expect(html).toBe('<html lang="fr" dir="ltr" data-seo-indexable="true" class="x"><head>');
    });

    it('ne touche que la balise racine', () => {
      const html = stampHtmlRoot('<html><body><p lang="en">x</p></body></html>', 'ja', false);
      expect(html).toContain('<html lang="ja" dir="ltr" data-seo-indexable="false">');
      expect(html).toContain('<p lang="en">');
    });
  });
});
