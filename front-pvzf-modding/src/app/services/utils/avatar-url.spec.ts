import { AVATAR_VARIANT_WIDTHS, avatarSrcsetForSlug, avatarUrlForSlug } from './avatar-url';
import { environment } from '../../../environments/environment';

describe('avatar-url', () => {
  const base = `${environment.apiUrl}/api/user/public`;

  describe('avatarUrlForSlug', () => {
    it('retourne null sans slug', () => {
      expect(avatarUrlForSlug(null)).toBeNull();
      expect(avatarUrlForSlug(undefined)).toBeNull();
      expect(avatarUrlForSlug('')).toBeNull();
    });

    it('construit l\'URL blob publique', () => {
      expect(avatarUrlForSlug('john')).toBe(`${base}/john/pdp`);
    });

    it('encode le slug', () => {
      expect(avatarUrlForSlug('a b/c')).toBe(`${base}/a%20b%2Fc/pdp`);
    });
  });

  describe('avatarSrcsetForSlug', () => {
    it('retourne null sans slug', () => {
      expect(avatarSrcsetForSlug(null)).toBeNull();
    });

    it('génère le srcset des largeurs par défaut', () => {
      const result = avatarSrcsetForSlug('john');
      AVATAR_VARIANT_WIDTHS.forEach((w) => {
        expect(result).toContain(`${base}/john/pdp?w=${w} ${w}w`);
      });
      expect(result?.split(', ').length).toBe(AVATAR_VARIANT_WIDTHS.length);
    });

    it('filtre les largeurs invalides', () => {
      expect(avatarSrcsetForSlug('john', [0, -5, NaN, 100])).toBe(
        `${base}/john/pdp?w=100 100w`,
      );
    });

    it('retourne null si aucune largeur valide', () => {
      expect(avatarSrcsetForSlug('john', [0, -1])).toBeNull();
    });
  });
});
