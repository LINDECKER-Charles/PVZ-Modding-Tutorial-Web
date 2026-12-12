import {
  IMMUTABLE_CACHE_CONTROL,
  REVALIDATE_CACHE_CONTROL,
  STABLE_ASSET_CACHE_CONTROL,
  staticCacheControl,
} from './http-cache-policy';

describe('staticCacheControl', () => {
  it('met en cache un an, immuables, les sorties hachées du build', () => {
    for (const file of [
      '/app/browser/main-BM2QHVBY.js',
      '/app/browser/chunk-Dwf6A_G-.js',
      '/app/browser/chunk-BS_FcHGJ.js',
      '/app/browser/polyfills-ABCDEFGH.js',
      '/app/browser/styles-NRFUZIZI.css',
      '/app/browser/media/hero-4XQ2Z7AB.png',
      'C:\\app\\browser\\chunk-DHOWtlMn.js',
    ]) {
      expect(staticCacheControl(file)).withContext(file).toBe(IMMUTABLE_CACHE_CONTROL);
    }
  });

  it('fait revalider les catalogues i18n à chaque usage', () => {
    expect(staticCacheControl('/app/browser/assets/i18n/en.json')).toBe(REVALIDATE_CACHE_CONTROL);
    expect(staticCacheControl('C:\\app\\browser\\assets\\i18n\\zh-Hans.json')).toBe(REVALIDATE_CACHE_CONTROL);
  });

  it('garde un cache court revalidé pour les assets à nom stable', () => {
    for (const file of [
      '/app/browser/assets/fonts/nunito-latin.woff2',
      '/app/browser/assets/pvzf/sun.96.avif',
      '/app/browser/favicon.ico',
      '/app/browser/main.js',
      '/app/browser/chunk-short.js',
    ]) {
      expect(staticCacheControl(file)).withContext(file).toBe(STABLE_ASSET_CACHE_CONTROL);
    }
  });
});
