import { spriteAvif, spriteDerivative, spriteWebp } from './sprite-derivatives';

describe('sprite-derivatives', () => {
  it('derive les URLs AVIF et WebP en variante 480 a partir du PNG', () => {
    expect(spriteAvif('assets/pvzf/sun.png')).toBe('assets/pvzf/sun.480.avif');
    expect(spriteWebp('/assets/pvzf/mascotte-idle.png')).toBe(
      '/assets/pvzf/mascotte-idle.480.webp',
    );
  });

  it('est insensible a la casse de l extension', () => {
    expect(spriteDerivative('assets/pvzf/sun.PNG', 'webp')).toBe('assets/pvzf/sun.480.webp');
  });

  it('retourne null pour les sources non PNG ou absentes', () => {
    expect(spriteDerivative('assets/pvzf/icon.svg', 'avif')).toBeNull();
    expect(spriteDerivative('assets/pvzf/photo.webp', 'webp')).toBeNull();
    expect(spriteDerivative(null, 'avif')).toBeNull();
    expect(spriteDerivative(undefined, 'webp')).toBeNull();
    expect(spriteDerivative('', 'avif')).toBeNull();
  });
});
