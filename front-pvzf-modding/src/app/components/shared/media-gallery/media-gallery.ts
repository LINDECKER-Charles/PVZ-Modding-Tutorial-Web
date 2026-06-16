import {
  ChangeDetectionStrategy,
  Component,
  HostListener,
  Input,
  computed,
  signal,
} from '@angular/core';
import { A11yModule } from '@angular/cdk/a11y';
import { TranslateModule } from '@ngx-translate/core';

import { MediaImage } from '../../../models/tutorial/tutorial.model';
import { resolveMediaImage } from '../../../services/utils/media-url';
import { ResponsiveImageComponent } from '../responsive-image/responsive-image';

/**
 * Grille responsive d'images ; chaque vignette ouvre une lightbox accessible
 * (dialog focus-trappé via cdkTrapFocus, ESC pour fermer, flèches gauche/droite
 * pour naviguer). `prefers-reduced-motion` respecté en CSS.
 * Les vignettes utilisent `<picture>` (srcset WebP) via ResponsiveImageComponent.
 */
@Component({
  selector: 'app-media-gallery',
  standalone: true,
  imports: [A11yModule, TranslateModule, ResponsiveImageComponent],
  templateUrl: './media-gallery.html',
  styleUrl: './media-gallery.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class MediaGalleryComponent {
  @Input({ required: true }) set images(value: MediaImage[] | null | undefined) {
    this.imagesSignal.set((value ?? []).filter((i) => !!i?.url).map(resolveMediaImage));
  }

  private readonly imagesSignal = signal<MediaImage[]>([]);
  protected readonly items = this.imagesSignal.asReadonly();

  /** Index ouvert dans la lightbox, ou null si fermée. */
  protected readonly openIndex = signal<number | null>(null);

  protected readonly current = computed<MediaImage | null>(() => {
    const idx = this.openIndex();
    return idx == null ? null : this.imagesSignal()[idx] ?? null;
  });

  protected readonly hasMultiple = computed(() => this.imagesSignal().length > 1);

  protected altFor(img: MediaImage): string {
    return img.alt?.trim() || img.caption?.trim() || '';
  }

  protected open(index: number): void {
    this.openIndex.set(index);
  }

  protected close(): void {
    this.openIndex.set(null);
  }

  protected prev(): void {
    this.step(-1);
  }

  protected next(): void {
    this.step(1);
  }

  private step(delta: number): void {
    const count = this.imagesSignal().length;
    const idx = this.openIndex();
    if (idx == null || count === 0) return;
    this.openIndex.set((idx + delta + count) % count);
  }

  @HostListener('document:keydown', ['$event'])
  protected onKeydown(event: KeyboardEvent): void {
    if (this.openIndex() == null) return;
    switch (event.key) {
      case 'Escape':
        event.preventDefault();
        this.close();
        break;
      case 'ArrowLeft':
        event.preventDefault();
        this.prev();
        break;
      case 'ArrowRight':
        event.preventDefault();
        this.next();
        break;
    }
  }
}
