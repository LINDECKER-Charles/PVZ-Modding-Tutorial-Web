import { environment } from '../../../environments/environment';
import { MediaImage } from '../../models/tutorial/tutorial.model';
import { resolveMediaImage, resolveMediaSrcset, resolveMediaUrl } from './media-url';

describe('media-url', () => {
  const api = environment.apiUrl;

  describe('resolveMediaUrl', () => {
    it('préfixe un chemin uploads/ relatif par apiUrl', () => {
      expect(resolveMediaUrl('uploads/users/1/lesson/x.webp')).toBe(`${api}/uploads/users/1/lesson/x.webp`);
    });

    it('normalise un slash de tête avant préfixage', () => {
      expect(resolveMediaUrl('/uploads/x.webp')).toBe(`${api}/uploads/x.webp`);
    });

    it('laisse intactes les URLs absolues, protocol-relative et data:', () => {
      expect(resolveMediaUrl('https://cdn.example/x.webp')).toBe('https://cdn.example/x.webp');
      expect(resolveMediaUrl('//cdn.example/x.webp')).toBe('//cdn.example/x.webp');
      expect(resolveMediaUrl('data:image/webp;base64,AAAA')).toBe('data:image/webp;base64,AAAA');
    });

    it('laisse intact tout chemin hors uploads/', () => {
      expect(resolveMediaUrl('assets/pvzf/sun.png')).toBe('assets/pvzf/sun.png');
    });

    it('retourne une chaîne vide pour une entrée nulle/vide', () => {
      expect(resolveMediaUrl(null)).toBe('');
      expect(resolveMediaUrl(undefined)).toBe('');
      expect(resolveMediaUrl('')).toBe('');
    });
  });

  describe('resolveMediaSrcset', () => {
    it('résout chaque URL en préservant les descripteurs', () => {
      const out = resolveMediaSrcset('uploads/a.480.webp 480w, uploads/a.webp 960w');
      expect(out).toBe(`${api}/uploads/a.480.webp 480w, ${api}/uploads/a.webp 960w`);
    });

    it('retourne null si vide', () => {
      expect(resolveMediaSrcset(null)).toBeNull();
      expect(resolveMediaSrcset('')).toBeNull();
    });
  });

  describe('resolveMediaImage', () => {
    it('absolutise url/srcset/avifSrcset et conserve les autres champs', () => {
      const input: MediaImage = {
        url: 'uploads/a.webp',
        srcset: 'uploads/a.480.webp 480w',
        avifSrcset: 'uploads/a.480.avif 480w',
        alt: 'A',
        width: 100,
      };
      expect(resolveMediaImage(input)).toEqual({
        url: `${api}/uploads/a.webp`,
        srcset: `${api}/uploads/a.480.webp 480w`,
        avifSrcset: `${api}/uploads/a.480.avif 480w`,
        alt: 'A',
        width: 100,
      });
    });

    it("n'ajoute pas de clé srcset/avifSrcset absente", () => {
      expect(resolveMediaImage({ url: 'uploads/a.webp', caption: 'Cap' })).toEqual({
        url: `${api}/uploads/a.webp`,
        caption: 'Cap',
      });
    });
  });
});
