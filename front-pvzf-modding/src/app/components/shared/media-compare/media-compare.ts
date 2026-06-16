import {
  ChangeDetectionStrategy,
  Component,
  Input,
  computed,
  inject,
  signal,
} from '@angular/core';
import { TranslateModule, TranslateService } from '@ngx-translate/core';

import { CompareMedia } from '../../../models/tutorial/tutorial.model';
import { resolveMediaUrl } from '../../../services/utils/media-url';

/**
 * Slider avant/après. Deux images superposées ; un `<input type="range">`
 * (0..100) pilote la largeur visible de la couche « après » via clip-path.
 * 100% clavier : les fleches deplacent le curseur, aria-valuetext annonce la
 * proportion avant/après. Labels affichés en petites pastilles.
 * Pas de transition sous `prefers-reduced-motion`.
 */
@Component({
  selector: 'app-media-compare',
  standalone: true,
  imports: [TranslateModule],
  templateUrl: './media-compare.html',
  styleUrl: './media-compare.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class MediaCompareComponent {
  private readonly translate = inject(TranslateService);

  @Input({ required: true }) set compare(value: CompareMedia | null | undefined) {
    this.compareSignal.set(
      value
        ? {
            ...value,
            beforeUrl: resolveMediaUrl(value.beforeUrl),
            afterUrl: resolveMediaUrl(value.afterUrl),
          }
        : null,
    );
  }

  private readonly compareSignal = signal<CompareMedia | null>(null);
  protected readonly data = this.compareSignal.asReadonly();

  /** Position du diviseur en pourcentage (0 = tout « avant », 100 = tout « après »). */
  protected readonly position = signal<number>(50);

  protected readonly beforeLabel = computed(
    () => this.compareSignal()?.beforeLabel?.trim()
      || this.translate.instant('shared.media.compareBefore'),
  );
  protected readonly afterLabel = computed(
    () => this.compareSignal()?.afterLabel?.trim()
      || this.translate.instant('shared.media.compareAfter'),
  );

  /** Annonce lue par les lecteurs d'écran : % avant / % après. */
  protected readonly valueText = computed(() => {
    const after = Math.round(this.position());
    return this.translate.instant('shared.media.compareValueText', {
      before: 100 - after,
      after,
      beforeLabel: this.beforeLabel(),
      afterLabel: this.afterLabel(),
    });
  });

  protected onInput(event: Event): void {
    const value = Number((event.target as HTMLInputElement).value);
    if (!Number.isNaN(value)) this.position.set(Math.min(100, Math.max(0, value)));
  }
}
