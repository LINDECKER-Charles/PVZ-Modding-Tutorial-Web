/**
 * Registre typé des sprites PvZ statiques (`public/assets/pvzf/*.png`) et de leurs
 * dérivés responsive pré-générés.
 *
 * Source de vérité : `scripts/generate-image-derivatives.mjs` + le manifest
 * `.cache/image-derivatives.json`. Convention de nommage des dérivés :
 * `{base}.{w}.{avif|webp}` pour les variantes de largeur, `{base}.png` en fallback.
 *
 * - `widths` reflète exactement les variantes existantes sur disque pour ce sprite
 *   (le générateur n'upscale jamais : les sources étroites n'ont que 96/192/480 ;
 *   la variante 480 est toujours émise mais bornée à la largeur source).
 * - `width`/`height` sont les dimensions intrinsèques du PNG source (anti-CLS).
 *
 * Cohérence registre <-> fichiers vérifiée par `npm run check:sprites`
 * (scripts/check-sprite-registry.mjs).
 */
export interface SpriteDef {
  /** Chemin sans extension, relatif à la racine servie (ex. `assets/pvzf/sun`). */
  base: string;
  /** Largeurs des dérivés `{base}.{w}.{avif|webp}` existants, croissantes. */
  widths: readonly number[];
  /** Largeur intrinsèque du PNG source. */
  width: number;
  /** Hauteur intrinsèque du PNG source. */
  height: number;
}

/** Paliers du générateur : sprites étroits (96/192/480) et set complet. */
const NARROW = [96, 192, 480] as const;
const FULL = [96, 192, 288, 384, 480, 576, 640, 768] as const;

export const PVZF_SPRITES = {
  arrow: { base: 'assets/pvzf/arrow', widths: NARROW, width: 208, height: 150 },
  book: { base: 'assets/pvzf/book', widths: NARROW, width: 209, height: 212 },
  brain: { base: 'assets/pvzf/brain', widths: NARROW, width: 283, height: 194 },
  bubble: { base: 'assets/pvzf/bubble', widths: FULL, width: 1536, height: 1024 },
  check: { base: 'assets/pvzf/check', widths: NARROW, width: 236, height: 204 },
  discord: { base: 'assets/pvzf/discord', widths: NARROW, width: 206, height: 159 },
  'fusion-logo': { base: 'assets/pvzf/fusion-logo', widths: FULL, width: 1254, height: 1254 },
  glove: { base: 'assets/pvzf/glove', widths: NARROW, width: 214, height: 212 },
  'gold-badge': { base: 'assets/pvzf/gold-badge', widths: FULL, width: 1024, height: 1024 },
  'golden-bean': { base: 'assets/pvzf/golden-bean', widths: FULL, width: 1254, height: 1254 },
  goodzombies: { base: 'assets/pvzf/goodzombies', widths: FULL, width: 1254, height: 1254 },
  'mascotte-idle': { base: 'assets/pvzf/mascotte-idle', widths: FULL, width: 1024, height: 1024 },
  'mascotte-protips': {
    base: 'assets/pvzf/mascotte-protips',
    widths: FULL,
    width: 1024,
    height: 1024,
  },
  'mascotte-thinking': {
    base: 'assets/pvzf/mascotte-thinking',
    widths: FULL,
    width: 1024,
    height: 1024,
  },
  'mascotte-warning': {
    base: 'assets/pvzf/mascotte-warning',
    widths: FULL,
    width: 1024,
    height: 1024,
  },
  panneau: { base: 'assets/pvzf/panneau', widths: FULL, width: 1536, height: 1024 },
  paper: { base: 'assets/pvzf/paper', widths: NARROW, width: 226, height: 211 },
  plant: { base: 'assets/pvzf/plant', widths: NARROW, width: 271, height: 211 },
  ruban: { base: 'assets/pvzf/ruban', widths: FULL, width: 1024, height: 1024 },
  'silver-lock': { base: 'assets/pvzf/silver-lock', widths: FULL, width: 1536, height: 1024 },
  sun: { base: 'assets/pvzf/sun', widths: [96, 192, 288, 480], width: 304, height: 255 },
  warning: { base: 'assets/pvzf/warning', widths: NARROW, width: 201, height: 175 },
} as const satisfies Record<string, SpriteDef>;

export type PvzfSpriteName = keyof typeof PVZF_SPRITES;

export interface SpriteSources {
  /** `{base}.{w}.avif {d}w, ...` */
  avifSrcset: string;
  /** `{base}.{w}.webp {d}w, ...` */
  webpSrcset: string;
  /** PNG source pleine taille. */
  fallbackSrc: string;
}

/**
 * Construit les srcsets AVIF/WebP et le fallback PNG d'un sprite.
 *
 * Le descripteur de largeur est borné à la largeur intrinsèque : la variante 480
 * d'une source plus étroite existe sur disque (URL stable du générateur) mais son
 * image réelle fait la largeur source — on annonce donc `min(w, width)w` au
 * navigateur pour un choix de candidat exact.
 */
export function spriteSources(def: SpriteDef): SpriteSources {
  const srcset = (ext: 'avif' | 'webp'): string =>
    def.widths.map((w) => `${def.base}.${w}.${ext} ${Math.min(w, def.width)}w`).join(', ');
  return {
    avifSrcset: srcset('avif'),
    webpSrcset: srcset('webp'),
    fallbackSrc: `${def.base}.png`,
  };
}
