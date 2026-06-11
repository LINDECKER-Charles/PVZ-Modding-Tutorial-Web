import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';

/** Valeur `sizes` par défaut : pleine largeur du conteneur, plafonnée au contenu. */
const DEFAULT_SIZES = '(min-width: 1024px) 960px, 100vw';

/**
 * `<img>` / `<picture>` responsive réutilisable, signal-first / OnPush.
 *
 * - `src` est le WebP pleine taille (toujours rendu sur `<img>` comme fallback).
 * - Si `srcset` est fourni, on émet un `<picture>` avec une `<source type="image/webp">`
 *   + `sizes` pour laisser le navigateur choisir la variante. Sinon, simple `<img>`.
 * - Si `srcsetAvif` est fourni (opt-in), on ajoute une `<source type="image/avif">` en
 *   tête : le navigateur prend l'AVIF s'il le supporte, sinon retombe sur le WebP. Sert
 *   les usages où les dérivés AVIF existent (assets statiques pré-générés, ou uploads une
 *   fois que le back émettra l'AVIF). Sans valeur, comportement WebP inchangé.
 * - `width`/`height` (dimensions intrinsèques) réservent le ratio et évitent le CLS.
 *
 * Composant de présentation pur : pas de logique de résolution d'alt ici, l'appelant
 * passe un `alt` déjà résolu (requis pour l'a11y/SEO, peut être vide si décoratif).
 */
@Component({
  selector: 'app-responsive-image',
  standalone: true,
  templateUrl: './responsive-image.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ResponsiveImageComponent {
  /** WebP pleine taille (fallback `<img src>`). */
  readonly src = input.required<string>();
  /** srcset des variantes WebP (`url 480w, url 960w, ...`). Optionnel. */
  readonly srcset = input<string | null>(null);
  /** srcset des variantes AVIF (`url 480w, ...`). Opt-in : émet une `<source image/avif>`. */
  readonly srcsetAvif = input<string | null>(null);
  /** Dimensions intrinsèques pour réserver le ratio (anti-CLS). */
  readonly width = input<number | null>(null);
  readonly height = input<number | null>(null);
  /** Texte alternatif déjà résolu par l'appelant (requis). */
  readonly alt = input.required<string>();
  /** Attribut `sizes` ; défaut raisonnable pleine largeur de contenu. */
  readonly sizes = input<string>(DEFAULT_SIZES);
  /** Classe appliquée à l'`<img>` (le conteneur reste celui de l'appelant). */
  readonly imgClass = input<string>('');
  /** Stratégie de chargement (`lazy` par défaut ; `eager` pour les images above-the-fold). */
  readonly loading = input<'lazy' | 'eager'>('lazy');
  /** `fetchpriority` ; `null` (défaut) = attribut absent, le navigateur décide. */
  readonly fetchpriority = input<'high' | 'low' | 'auto' | null>(null);

  protected readonly hasSrcset = computed(() => !!this.srcset()?.trim());
  protected readonly hasAvif = computed(() => !!this.srcsetAvif()?.trim());
}
