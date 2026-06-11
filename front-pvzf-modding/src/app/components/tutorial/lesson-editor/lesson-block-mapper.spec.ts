import { ContentBlock, MediaImage } from '../../../models/tutorial/tutorial.model';
import { CALLOUT_VARIANTS } from '../../../models/tutorial/callout-catalog';
import {
  GALLERY_MAX,
  blockHasError,
  blocksValid,
  calloutSeed,
  collectCompare,
  collectImages,
  comparePreview,
  fromContentBlock,
  fromDifficultyControl,
  imagePreview,
  isEmptyBlock,
  makeBlock,
  makeImageRow,
  markBlockTouched,
  seedImages,
  toContentBlock,
  toDifficultyControl,
  toInput,
} from './lesson-block-mapper';

/**
 * Mapping pur blocs éditables <-> ContentBlock : aucune dépendance Angular
 * instanciée via DI, donc AUCUN TestBed (fonctions appelées directement).
 */
describe('lesson-block-mapper', () => {

  // --- Construction -----------------------------------------------------------

  describe('makeBlock', () => {
    it('construit un bloc vierge avec des uids croissants', () => {
      const a = makeBlock('markdown');
      const b = makeBlock('markdown');
      expect(b.uid).toBeGreaterThan(a.uid);
      expect(a.id).toBeUndefined();
      expect(a.type).toBe('markdown');
      expect(a.markdown.value).toBe('');
      expect(a.language.value).toBe('csharp');
      expect(a.images().length).toBe(0);
      expect(a.beforeUploading()).toBeFalse();
      expect(a.afterUploading()).toBeFalse();
    });

    it('réutilise un id back >= 0 et ignore un id négatif (bloc synthétisé)', () => {
      expect(makeBlock('markdown', { id: 7 }).id).toBe(7);
      expect(makeBlock('markdown', { id: -1 }).id).toBeUndefined();
    });

    it('hydrate les champs depuis le seed (callout + compare)', () => {
      const callout = makeBlock('callout', { calloutVariant: 'tip', heading: 'H', markdown: 'B' });
      expect(callout.calloutVariant.value).toBe('tip');
      expect(callout.heading.value).toBe('H');
      expect(callout.markdown.value).toBe('B');

      const compare = makeBlock('compare', {
        compare: { beforeUrl: 'b', afterUrl: 'a', beforeLabel: 'BL', afterLabel: 'AL' },
      });
      expect(compare.beforeUrl.value).toBe('b');
      expect(compare.afterUrl.value).toBe('a');
      expect(compare.beforeLabel.value).toBe('BL');
      expect(compare.afterLabel.value).toBe('AL');
    });
  });

  describe('seedImages', () => {
    it('image : une seule ligne (seed tronqué à 1)', () => {
      const rows = seedImages('image', [{ url: 'u1' }, { url: 'u2' }] as MediaImage[]);
      expect(rows.length).toBe(1);
      expect(rows[0].url.value).toBe('u1');
    });

    it('image sans seed : une ligne vide', () => {
      const rows = seedImages('image');
      expect(rows.length).toBe(1);
      expect(rows[0].url.value).toBe('');
    });

    it('gallery : toutes les lignes du seed', () => {
      const rows = seedImages('gallery', [{ url: 'u1' }, { url: 'u2' }] as MediaImage[]);
      expect(rows.map((r) => r.url.value)).toEqual(['u1', 'u2']);
    });

    it('types non média : aucune ligne', () => {
      expect(seedImages('markdown').length).toBe(0);
      expect(seedImages('compare').length).toBe(0);
    });
  });

  describe('makeImageRow', () => {
    it('capture url/caption/alt + variantes Sharp du seed', () => {
      const row = makeImageRow({ url: 'u', caption: 'c', alt: 'a', srcset: 's 480w', width: 800, height: 600 });
      expect(row.url.value).toBe('u');
      expect(row.caption.value).toBe('c');
      expect(row.alt.value).toBe('a');
      expect(row.variants()).toEqual({ srcset: 's 480w', width: 800, height: 600 });
      expect(row.uploading()).toBeFalse();
    });
  });

  describe('fromContentBlock', () => {
    it('reconstruit un bloc éditable depuis un ContentBlock', () => {
      const block = fromContentBlock({ id: 3, order: 1, type: 'code', code: 'x();', language: 'lua', fileName: 'f.lua' } as ContentBlock);
      expect(block.id).toBe(3);
      expect(block.type).toBe('code');
      expect(block.code.value).toBe('x();');
      expect(block.language.value).toBe('lua');
      expect(block.fileName.value).toBe('f.lua');
    });
  });

  describe('calloutSeed', () => {
    it('résout heading/corps d exemple via le resolver i18n', () => {
      const variant = CALLOUT_VARIANTS[0];
      const seed = calloutSeed(variant, (key) => `t:${key}`);
      expect(seed.type).toBe('callout');
      expect(seed.calloutVariant).toBe(variant.id);
      expect(seed.heading).toBe(`t:${variant.headingKey}`);
      expect(seed.markdown).toBe(`t:${variant.sampleKey}`);
    });
  });

  // --- Difficulté ----------------------------------------------------------------

  describe('difficulté', () => {
    it('toDifficultyControl borne 1..3 et retombe sur ""', () => {
      expect(toDifficultyControl(1)).toBe('1');
      expect(toDifficultyControl(3)).toBe('3');
      expect(toDifficultyControl(0)).toBe('');
      expect(toDifficultyControl(4)).toBe('');
      expect(toDifficultyControl(null)).toBe('');
      expect(toDifficultyControl(undefined)).toBe('');
    });

    it('fromDifficultyControl convertit ou retourne undefined', () => {
      expect(fromDifficultyControl('2')).toBe(2);
      expect(fromDifficultyControl('')).toBeUndefined();
    });
  });

  // --- Projections ----------------------------------------------------------------

  describe('toContentBlock', () => {
    it('markdown : id synthétique négatif quand non persisté', () => {
      const cb = toContentBlock(makeBlock('markdown', { markdown: '# Hi' }), 2);
      expect(cb.id).toBe(-3);
      expect(cb.order).toBe(2);
      expect(cb.markdown).toBe('# Hi');
    });

    it('code : fileName vide -> undefined', () => {
      const block = makeBlock('code', { code: 'x', language: 'lua' });
      block.fileName.setValue('   ');
      const cb = toContentBlock(block, 0);
      expect(cb.code).toBe('x');
      expect(cb.language).toBe('lua');
      expect(cb.fileName).toBeUndefined();
    });

    it('video : provider/id parsés depuis l url', () => {
      const block = makeBlock('video', { videoUrl: 'https://youtu.be/dQw4w9WgXcQ', videoTitle: 'Clip' });
      const cb = toContentBlock(block, 0);
      expect(cb.videoProvider).toBe('youtube');
      expect(cb.videoId).toBe('dQw4w9WgXcQ');
      expect(cb.videoTitle).toBe('Clip');
    });

    it('video : champs vides -> undefined', () => {
      const cb = toContentBlock(makeBlock('video'), 0);
      expect(cb.videoUrl).toBeUndefined();
      expect(cb.videoTitle).toBeUndefined();
      expect(cb.videoProvider).toBeUndefined();
    });

    it('callout : variante/heading vides -> undefined, corps conservé', () => {
      const block = makeBlock('callout', { markdown: 'body' });
      const cb = toContentBlock(block, 0);
      expect(cb.calloutVariant).toBeUndefined();
      expect(cb.heading).toBeUndefined();
      expect(cb.markdown).toBe('body');
    });

    it('image/gallery : projette les lignes ; compare : projette les côtés', () => {
      const img = makeBlock('image', { images: [{ url: 'u', alt: 'a' }] });
      expect(toContentBlock(img, 0).images).toEqual([{ url: 'u', alt: 'a' }]);

      const cmp = makeBlock('compare', { compare: { beforeUrl: 'b', afterUrl: 'a' } });
      expect(toContentBlock(cmp, 0).compare).toEqual({ beforeUrl: 'b', afterUrl: 'a' });
    });
  });

  describe('toInput', () => {
    it('propage l id back et l ordre', () => {
      const input = toInput(makeBlock('markdown', { id: 5, markdown: 'm' }), 3);
      expect(input.id).toBe(5);
      expect(input.order).toBe(3);
      expect(input.markdown).toBe('m');
    });

    it('omet l id des blocs non persistés', () => {
      expect(toInput(makeBlock('markdown'), 0).id).toBeUndefined();
    });

    it('video : titre trimé (chaîne vide conservée), url parsée', () => {
      const block = makeBlock('video', { videoUrl: 'https://youtu.be/dQw4w9WgXcQ' });
      const input = toInput(block, 0);
      expect(input.videoTitle).toBe('');
      expect(input.videoId).toBe('dQw4w9WgXcQ');
    });

    it('code / callout / image / compare : mêmes projections que la preview', () => {
      const code = makeBlock('code', { code: 'y', fileName: ' f.cs ' });
      expect(toInput(code, 0).fileName).toBe('f.cs');

      const callout = makeBlock('callout', { calloutVariant: 'tip', heading: 'H', markdown: 'B' });
      expect(toInput(callout, 0).calloutVariant).toBe('tip');

      const gallery = makeBlock('gallery', { images: [{ url: 'u' }] });
      expect(toInput(gallery, 0).images).toEqual([{ url: 'u' }]);

      const cmp = makeBlock('compare', { compare: { beforeUrl: 'b', afterUrl: 'a' } });
      expect(toInput(cmp, 0).compare).toEqual({ beforeUrl: 'b', afterUrl: 'a' });
    });
  });

  describe('collectImages', () => {
    it('ignore les lignes sans url et n émet que les champs renseignés', () => {
      const block = makeBlock('gallery', {
        images: [{ url: '' }, { url: ' u ', caption: ' c ', alt: '', srcset: 's', width: 10, height: 5 }],
      });
      const images = collectImages(block);
      expect(images.length).toBe(1);
      expect(images[0]).toEqual({ url: 'u', caption: 'c', srcset: 's', width: 10, height: 5 });
      expect('alt' in images[0]).toBeFalse();
    });
  });

  describe('collectCompare', () => {
    it('trim les urls et omet les labels vides', () => {
      const block = makeBlock('compare', { compare: { beforeUrl: ' b ', afterUrl: 'a', beforeLabel: 'BL' } });
      expect(collectCompare(block)).toEqual({ beforeUrl: 'b', afterUrl: 'a', beforeLabel: 'BL' });
    });
  });

  describe('aperçus', () => {
    it('imagePreview projette les champs trim/undefined', () => {
      const row = makeImageRow();
      row.url.setValue('  http://x  ');
      row.caption.setValue('');
      const preview = imagePreview(row);
      expect(preview.url).toBe('http://x');
      expect(preview.caption).toBeUndefined();
      expect(preview.srcset).toBeUndefined();
    });

    it('comparePreview null tant qu une url manque, sinon projette', () => {
      const block = makeBlock('compare');
      expect(comparePreview(block)).toBeNull();
      block.beforeUrl.setValue('http://b');
      expect(comparePreview(block)).toBeNull();
      block.afterUrl.setValue('http://a');
      block.beforeLabel.setValue('Before');
      const preview = comparePreview(block)!;
      expect(preview.beforeUrl).toBe('http://b');
      expect(preview.beforeLabel).toBe('Before');
    });
  });

  // --- Validation : blockHasError / isEmptyBlock / blocksValid -----------------

  describe('blockHasError', () => {
    it('markdown vide => pas d erreur (c est "empty"), trop long => erreur', () => {
      const b = makeBlock('markdown');
      expect(blockHasError(b)).toBeFalse();
      b.markdown.setValue('a'.repeat(80_001));
      expect(blockHasError(b)).toBeTrue();
    });

    it('video : titre requis + url invalide', () => {
      const b = makeBlock('video');
      expect(blockHasError(b)).toBeTrue(); // pas de titre
      b.videoTitle.setValue('Clip');
      b.videoUrl.setValue('not-a-url');
      expect(blockHasError(b)).toBeTrue(); // url non parsable
      b.videoUrl.setValue('https://youtu.be/dQw4w9WgXcQ');
      expect(blockHasError(b)).toBeFalse();
    });

    it('callout : variante absente => erreur', () => {
      const b = makeBlock('callout');
      expect(blockHasError(b)).toBeTrue();
      b.calloutVariant.setValue('tip');
      b.markdown.setValue('body');
      expect(blockHasError(b)).toBeFalse();
    });

    it('image : première url requise', () => {
      const b = makeBlock('image');
      expect(blockHasError(b)).toBeTrue();
      b.images()[0].url.setValue('http://x');
      expect(blockHasError(b)).toBeFalse();
    });

    it('gallery : au moins une url remplie, bornée à GALLERY_MAX', () => {
      const b = makeBlock('gallery');
      expect(blockHasError(b)).toBeTrue();
      b.images()[0].url.setValue('http://x');
      expect(blockHasError(b)).toBeFalse();

      const tooMany = Array.from({ length: GALLERY_MAX + 1 }, (_, i) => ({ url: `u${i}` }));
      const over = makeBlock('gallery', { images: tooMany });
      expect(blockHasError(over)).toBeTrue();
    });

    it('compare : deux urls requises', () => {
      const b = makeBlock('compare');
      expect(blockHasError(b)).toBeTrue();
      b.beforeUrl.setValue('http://b');
      b.afterUrl.setValue('http://a');
      expect(blockHasError(b)).toBeFalse();
    });

    it('code : trop long => erreur', () => {
      const b = makeBlock('code');
      b.code.setValue('a'.repeat(40_001));
      expect(blockHasError(b)).toBeTrue();
    });
  });

  describe('isEmptyBlock', () => {
    it('détecte le vide par type de bloc', () => {
      expect(isEmptyBlock(makeBlock('markdown'))).toBeTrue();
      expect(isEmptyBlock(makeBlock('markdown', { markdown: 'x' }))).toBeFalse();
      expect(isEmptyBlock(makeBlock('code'))).toBeTrue();
      expect(isEmptyBlock(makeBlock('video'))).toBeTrue();
      expect(isEmptyBlock(makeBlock('callout'))).toBeTrue();
      expect(isEmptyBlock(makeBlock('image'))).toBeTrue();
      expect(isEmptyBlock(makeBlock('image', { images: [{ url: 'u' }] }))).toBeFalse();
      expect(isEmptyBlock(makeBlock('compare'))).toBeTrue();
      expect(isEmptyBlock(makeBlock('compare', { compare: { beforeUrl: 'b', afterUrl: '' } }))).toBeFalse();
    });
  });

  describe('blocksValid', () => {
    it('faux sans bloc, faux si un bloc est vide ou en erreur, vrai sinon', () => {
      expect(blocksValid([])).toBeFalse();
      expect(blocksValid([makeBlock('markdown')])).toBeFalse(); // vide
      const filled = makeBlock('markdown', { markdown: 'ok' });
      expect(blocksValid([filled])).toBeTrue();
      const broken = makeBlock('video'); // titre manquant
      broken.videoUrl.setValue('https://youtu.be/dQw4w9WgXcQ');
      expect(blocksValid([filled, broken])).toBeFalse();
    });
  });

  describe('markBlockTouched', () => {
    it('marque touchés les contrôles du bloc et de ses lignes d image', () => {
      const block = makeBlock('gallery');
      expect(block.markdown.touched).toBeFalse();
      markBlockTouched(block);
      expect(block.markdown.touched).toBeTrue();
      expect(block.code.touched).toBeTrue();
      expect(block.videoUrl.touched).toBeTrue();
      expect(block.beforeUrl.touched).toBeTrue();
      expect(block.images()[0].url.touched).toBeTrue();
      expect(block.images()[0].alt.touched).toBeTrue();
    });
  });
});
