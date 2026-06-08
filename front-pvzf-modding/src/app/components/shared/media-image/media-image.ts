import {
  ChangeDetectionStrategy,
  Component,
  Input,
  computed,
  signal,
} from '@angular/core';

import { MediaImage } from '../../../models/tutorial/tutorial.model';

/**
 * Rend une image de leçon en `<figure>` : image lazy, alt résolu
 * (alt explicite > caption > vide décoratif), légende optionnelle.
 * Wrapper en aspect-ratio pour éviter tout layout shift avant chargement.
 */
@Component({
  selector: 'app-media-image',
  standalone: true,
  templateUrl: './media-image.html',
  styleUrl: './media-image.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class MediaImageComponent {
  @Input({ required: true }) set image(value: MediaImage | null | undefined) {
    this.imageSignal.set(value ?? null);
  }

  private readonly imageSignal = signal<MediaImage | null>(null);

  protected readonly src = computed(() => this.imageSignal()?.url ?? '');
  protected readonly caption = computed(() => this.imageSignal()?.caption?.trim() || '');
  /** alt explicite, sinon caption, sinon chaine vide (image décorative). */
  protected readonly alt = computed(() => {
    const img = this.imageSignal();
    return (img?.alt?.trim() || img?.caption?.trim() || '');
  });
}
