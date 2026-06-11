import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';

import { ResponsiveImageComponent } from '../responsive-image/responsive-image';
import { PVZF_SPRITES, PvzfSpriteName, spriteSources } from './pvzf-sprites';

/**
 * Sprite PvZ statique responsive : wrapper fin au-dessus de `ResponsiveImageComponent`
 * (qui porte toute la logique `<picture>` AVIF > WebP > PNG), alimenté par le registre
 * typé `PVZF_SPRITES`.
 *
 * Sémantique `sizes` :
 * - `sizes` explicite si fourni (media queries complexes), sinon
 * - `displaySize` (taille d'affichage en px CSS) -> `"{n}px"`, sinon
 * - largeur intrinsèque du sprite (jamais le défaut pleine-largeur de
 *   ResponsiveImage, inadapté aux sprites décoratifs).
 *
 * A11y : `alt` vide (défaut) = sprite décoratif -> `alt=""` + `aria-hidden="true"`
 * posé sur l'hôte (conforme à la règle iconographie du projet).
 */
@Component({
  selector: 'app-pvzf-sprite',
  standalone: true,
  imports: [ResponsiveImageComponent],
  templateUrl: './pvzf-sprite.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: {
    '[attr.aria-hidden]': "decorative() ? 'true' : null",
  },
})
export class PvzfSpriteComponent {
  /** Nom du sprite dans le registre `PVZF_SPRITES`. */
  readonly name = input.required<PvzfSpriteName>();
  /** Taille d'affichage en px CSS ; dérive `sizes="{n}px"`. */
  readonly displaySize = input<number | null>(null);
  /** Attribut `sizes` explicite ; prioritaire sur `displaySize`. */
  readonly sizes = input<string | null>(null);
  /** Texte alternatif ; vide (défaut) = décoratif (`alt=""` + `aria-hidden`). */
  readonly alt = input<string>('');
  /** Classe appliquée à l'`<img>` rendu. */
  readonly imgClass = input<string>('');
  /** Stratégie de chargement (`lazy` par défaut). */
  readonly loading = input<'lazy' | 'eager'>('lazy');
  /** `fetchpriority` ; `null` (défaut) = attribut absent. */
  readonly fetchpriority = input<'high' | 'low' | 'auto' | null>(null);

  protected readonly def = computed(() => PVZF_SPRITES[this.name()]);
  protected readonly sources = computed(() => spriteSources(this.def()));
  protected readonly decorative = computed(() => this.alt().trim() === '');
  protected readonly resolvedSizes = computed(() => {
    const explicit = this.sizes();
    if (explicit?.trim()) return explicit;
    const displaySize = this.displaySize();
    return displaySize !== null && displaySize > 0
      ? `${displaySize}px`
      : `${this.def().width}px`;
  });

  /**
   * Attributs `width`/`height` rendus sur l'`<img>`.
   *
   * Avec `displaySize`, on émet la taille d'affichage (ratio intrinsèque préservé)
   * et non les dimensions intrinsèques : c'est la parité avec l'ancien markup
   * `<img width="22" height="22">`, et c'est nécessaire car le CSS scopé du parent
   * n'atteint PAS l'`<img>` rendu dans le template de ResponsiveImage (encapsulation
   * émulée — vérifié empiriquement). Un attribut reste surchargeable par toute règle
   * CSS, contrairement à un style inline.
   */
  protected readonly renderedWidth = computed(() => {
    const displaySize = this.displaySize();
    return displaySize !== null && displaySize > 0 ? displaySize : this.def().width;
  });
  protected readonly renderedHeight = computed(() => {
    const displaySize = this.displaySize();
    if (displaySize === null || displaySize <= 0) return this.def().height;
    return Math.round((displaySize * this.def().height) / this.def().width);
  });
}
