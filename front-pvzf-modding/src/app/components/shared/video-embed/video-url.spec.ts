import { buildEmbedUrl, parseVideoUrl } from './video-url';

describe('video-url', () => {
  describe('parseVideoUrl', () => {
    const YT_ID = 'dQw4w9WgXcQ';

    it('retourne null pour entrée vide / invalide', () => {
      expect(parseVideoUrl(null)).toBeNull();
      expect(parseVideoUrl(undefined)).toBeNull();
      expect(parseVideoUrl('')).toBeNull();
      expect(parseVideoUrl('pas une url')).toBeNull();
    });

    it('rejette les protocoles non http(s)', () => {
      expect(parseVideoUrl(`ftp://youtu.be/${YT_ID}`)).toBeNull();
      expect(parseVideoUrl(`javascript:alert(1)//youtu.be/${YT_ID}`)).toBeNull();
    });

    it('parse youtu.be/<id>', () => {
      expect(parseVideoUrl(`https://youtu.be/${YT_ID}`)).toEqual({
        provider: 'youtube',
        videoId: YT_ID,
      });
    });

    it('parse youtube.com/watch?v=<id> (www + nocookie + m)', () => {
      expect(parseVideoUrl(`https://www.youtube.com/watch?v=${YT_ID}`)).toEqual({
        provider: 'youtube',
        videoId: YT_ID,
      });
      expect(parseVideoUrl(`https://youtube-nocookie.com/watch?v=${YT_ID}`)?.videoId).toBe(YT_ID);
      expect(parseVideoUrl(`https://m.youtube.com/watch?v=${YT_ID}`)?.videoId).toBe(YT_ID);
    });

    it('parse /embed, /shorts, /v', () => {
      expect(parseVideoUrl(`https://youtube.com/embed/${YT_ID}`)?.videoId).toBe(YT_ID);
      expect(parseVideoUrl(`https://youtube.com/shorts/${YT_ID}`)?.videoId).toBe(YT_ID);
      expect(parseVideoUrl(`https://youtube.com/v/${YT_ID}`)?.videoId).toBe(YT_ID);
    });

    it('youtube.com sans id reconnaissable -> null', () => {
      expect(parseVideoUrl('https://youtube.com/feed/subscriptions')).toBeNull();
      expect(parseVideoUrl('https://youtube.com/')).toBeNull();
    });

    it('rejette un id youtube mal formé', () => {
      expect(parseVideoUrl('https://youtu.be/short')).toBeNull();
      expect(parseVideoUrl('https://youtu.be/way-too-long-id-here')).toBeNull();
    });

    it('parse vimeo.com/<id> et player.vimeo.com/video/<id>', () => {
      expect(parseVideoUrl('https://vimeo.com/123456789')).toEqual({
        provider: 'vimeo',
        videoId: '123456789',
      });
      expect(parseVideoUrl('https://player.vimeo.com/video/987654321')?.videoId).toBe('987654321');
    });

    it('rejette un id vimeo non numérique', () => {
      expect(parseVideoUrl('https://vimeo.com/abc')).toBeNull();
    });

    it('retourne null pour un hôte inconnu', () => {
      expect(parseVideoUrl('https://dailymotion.com/video/x123')).toBeNull();
    });
  });

  describe('buildEmbedUrl', () => {
    it('construit l\'URL no-cookie YouTube', () => {
      expect(buildEmbedUrl('youtube', 'dQw4w9WgXcQ')).toBe(
        'https://www.youtube-nocookie.com/embed/dQw4w9WgXcQ',
      );
    });

    it('construit l\'URL player Vimeo', () => {
      expect(buildEmbedUrl('vimeo', '123456789')).toBe(
        'https://player.vimeo.com/video/123456789',
      );
    });

    it('retourne null si id invalide pour le provider', () => {
      expect(buildEmbedUrl('youtube', 'bad')).toBeNull();
      expect(buildEmbedUrl('vimeo', 'nope')).toBeNull();
    });

    it('retourne null pour un provider inconnu', () => {
      expect(buildEmbedUrl('tiktok' as never, '123')).toBeNull();
    });
  });
});
