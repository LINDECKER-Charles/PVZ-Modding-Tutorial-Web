import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { TranslateModule } from '@ngx-translate/core';

/**
 * Barre de progression (0..100) à remplissage « fusion ».
 * Factorisée depuis le curriculum. `role=progressbar` + valeurs ARIA.
 * `label` déjà résolu sinon repli sur `shared.ui.progBar.label`.
 */
@Component({
  selector: 'app-prog-bar',
  standalone: true,
  imports: [TranslateModule],
  templateUrl: './prog-bar.html',
  styleUrl: './prog-bar.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ProgBarComponent {
  /** Pourcentage brut (borné à [0, 100]). */
  readonly value = input.required<number>();
  /** Libellé accessible déjà résolu (optionnel). */
  readonly label = input<string | null>(null);

  protected readonly pct = computed(() =>
    Math.min(100, Math.max(0, Math.round(this.value()))),
  );
}
