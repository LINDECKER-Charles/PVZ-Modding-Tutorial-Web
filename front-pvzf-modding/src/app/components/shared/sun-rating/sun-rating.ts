import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { TranslateModule } from '@ngx-translate/core';

import { PvzfSpriteComponent } from '../pvzf-sprite/pvzf-sprite';

/**
 * Affichage en lecture d'une difficulté 1..max en soleils (état « off » grisé).
 * Factorisé depuis le curriculum. Libellé accessible via `aria-label`.
 */
@Component({
  selector: 'app-sun-rating',
  standalone: true,
  imports: [TranslateModule, PvzfSpriteComponent],
  templateUrl: './sun-rating.html',
  styleUrl: './sun-rating.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SunRatingComponent {
  /** Difficulté brute (bornée à [1, max]). */
  readonly value = input.required<number>();
  /** Échelle (3 soleils par défaut). */
  readonly max = input<number>(3);

  protected readonly clamped = computed(() =>
    Math.min(this.max(), Math.max(1, Math.round(this.value()))),
  );

  protected readonly scale = computed(() =>
    Array.from({ length: Math.max(1, this.max()) }, (_, i) => i + 1),
  );
}
