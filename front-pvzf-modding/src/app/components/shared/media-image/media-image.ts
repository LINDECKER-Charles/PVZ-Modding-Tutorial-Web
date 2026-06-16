import {
  ChangeDetectionStrategy,
  Component,
  Input,
  computed,
  signal,
} from '@angular/core';

import { MediaImage } from '../../../models/tutorial/tutorial.model';
import { resolveMediaImage } from '../../../services/utils/media-url';
import { ResponsiveImageComponent } from '../responsive-image/responsive-image';

/**
 * Rend une image de leçon en `<figure>` : `<picture>` responsive (WebP + srcset
 * si disponible), alt résolu (alt explicite > caption > vide décoratif), légende
 * optionnelle. Wrapper en aspect-ratio pour éviter tout layout shift.
 *
 * Le rendu `<picture>` est délégué à `ResponsiveImageComponent` à partir des
 * champs étendus de `MediaImage` (srcset/avifSrcset/width/height, rétrocompatibles).
 */
@Component({
  selector: 'app-media-image',
  standalone: true,
  imports: [ResponsiveImageComponent],
  templateUrl: './media-image.html',
  styleUrl: './media-image.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class MediaImageComponent {
  @Input({ required: true }) set image(value: MediaImage | null | undefined) {
    this.imageSignal.set(value ? resolveMediaImage(value) : null);
  }

  private readonly imageSignal = signal<MediaImage | null>(null);

  protected readonly src = computed(() => this.imageSignal()?.url ?? '');
  protected readonly srcset = computed(() => this.imageSignal()?.srcset ?? null);
  protected readonly avifSrcset = computed(() => this.imageSignal()?.avifSrcset ?? null);
  protected readonly width = computed(() => this.imageSignal()?.width ?? null);
  protected readonly height = computed(() => this.imageSignal()?.height ?? null);
  protected readonly caption = computed(() => this.imageSignal()?.caption?.trim() || '');
  /** alt explicite, sinon caption, sinon chaine vide (image décorative). */
  protected readonly alt = computed(() => {
    const img = this.imageSignal();
    return (img?.alt?.trim() || img?.caption?.trim() || '');
  });
}
