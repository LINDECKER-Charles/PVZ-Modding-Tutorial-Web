import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { TranslateModule } from '@ngx-translate/core';

import { spriteAvif, spriteWebp } from '../../../services/utils/sprite-derivatives';

/** Mascotte illustrant l'état : `idle` (vide global) ou `thinking` (vide après filtre). */
export type EmptyMascot = 'idle' | 'thinking';

/**
 * État « vide » illustré (mascotte + titre + message + slot CTA).
 * Gère le double cas vide global / vide pour un filtre via le choix de mascotte.
 * Le titre/message sont passés déjà résolus ; le titre retombe sur `common.empty`.
 */
@Component({
  selector: 'app-empty-state',
  standalone: true,
  imports: [TranslateModule],
  templateUrl: './empty-state.html',
  styleUrl: './empty-state.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class EmptyStateComponent {
  readonly mascot = input<EmptyMascot>('idle');
  /** Titre déjà résolu ; si absent, repli sur la clé générique `common.empty`. */
  readonly title = input<string | null>(null);
  /** Paragraphe d'explication déjà résolu (optionnel). */
  readonly message = input<string | null>(null);

  protected readonly mascotSrc = computed(
    () => `/assets/pvzf/mascotte-${this.mascot()}.png`,
  );
  protected readonly mascotAvif = computed(() => spriteAvif(this.mascotSrc()));
  protected readonly mascotWebp = computed(() => spriteWebp(this.mascotSrc()));
}
