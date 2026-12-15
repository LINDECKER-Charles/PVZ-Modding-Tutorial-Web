import { isPublicFont } from './font-cors-policy';

describe('isPublicFont', () => {
  it('reconnaît les polices auto-hébergées, quel que soit le séparateur', () => {
    for (const file of [
      '/app/browser/assets/fonts/luckiest-guy-latin.woff2',
      'C:\\app\\browser\\assets\\fonts\\nunito-latin-ext.woff2',
    ]) {
      expect(isPublicFont(file)).withContext(file).toBeTrue();
    }
  });

  it('laisse les autres fichiers sans CORS', () => {
    for (const file of [
      '/app/browser/assets/email/fusion-logo.png',
      '/app/browser/assets/i18n/fr.json',
      '/app/browser/assets/fonts/readme.txt',
      '/app/browser/fonts/nunito-latin.woff2',
      '/app/browser/main-BM2QHVBY.js',
    ]) {
      expect(isPublicFont(file)).withContext(file).toBeFalse();
    }
  });
});
