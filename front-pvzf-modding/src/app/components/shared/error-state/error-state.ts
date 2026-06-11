import { ChangeDetectionStrategy, Component, input, output } from '@angular/core';
import { TranslateModule } from '@ngx-translate/core';

import { PvzfSpriteComponent } from '../pvzf-sprite/pvzf-sprite';

/**
 * État « erreur » illustré (mascotte zombie + titre + message + bouton Réessayer).
 * Titre/message déjà résolus, sinon repli sur les clés `shared.ui.errorState.*`.
 * Le bouton retry n'apparaît que si `retryable` est vrai ; le clic émet `retry`.
 */
@Component({
  selector: 'app-error-state',
  standalone: true,
  imports: [TranslateModule, PvzfSpriteComponent],
  templateUrl: './error-state.html',
  styleUrl: './error-state.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ErrorStateComponent {
  readonly title = input<string | null>(null);
  readonly message = input<string | null>(null);
  /** Affiche (ou non) le bouton « Réessayer ». */
  readonly retryable = input<boolean>(true);

  readonly retry = output<void>();
}
