/**
 * Dérivés optimisés des sprites statiques (générés au build par
 * `scripts/generate-image-derivatives.mjs` : WebP/AVIF, variante bornée à 480 px).
 *
 * Convention de nommage alignée sur la feature 02 (back ImageProcessingService) :
 * `{nom}.480.{ext}` à côté du PNG source. Les sprites étant tous affichés bien en
 * dessous de 480 px CSS, la variante 480 couvre aussi les écrans haute densité.
 */

/**
 * URL du dérivé `format` d'un sprite statique `.png`, ou `null` si la source
 * n'est pas un PNG (pas de `<source>` à émettre — l'`<img>` fallback suffit).
 */
export function spriteDerivative(
  src: string | null | undefined,
  format: 'avif' | 'webp',
): string | null {
  if (!src || !/\.png$/i.test(src)) return null;
  return src.replace(/\.png$/i, `.480.${format}`);
}

export const spriteAvif = (src: string | null | undefined): string | null =>
  spriteDerivative(src, 'avif');

export const spriteWebp = (src: string | null | undefined): string | null =>
  spriteDerivative(src, 'webp');
