import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';

import { spriteAvif, spriteWebp } from '../../../../../services/utils/sprite-derivatives';

/**
 * Carte de section (charte `.adm-panel`) : en-tête (sprite + titre + sous-titre +
 * slot d'actions) et corps projeté. Le corps peut être « flush » (sans padding)
 * pour les tables pleine largeur.
 */
@Component({
  selector: 'app-admin-panel',
  standalone: true,
  templateUrl: './admin-panel.html',
  styleUrl: './admin-panel.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AdminPanel {
  public readonly title = input.required<string>();
  public readonly subtitle = input('');
  /** Sprite PvZ décoratif d'en-tête (nom sans extension, ex. `sun`). */
  public readonly sprite = input<string | null>(null);
  /** Supprime le padding du corps (tables pleine largeur). */
  public readonly flush = input(false);

  protected readonly spriteSrc = computed(() => {
    const name = this.sprite();
    return name ? `assets/pvzf/${name}.png` : null;
  });
  protected readonly spriteAvifSrc = computed(() => spriteAvif(this.spriteSrc()));
  protected readonly spriteWebpSrc = computed(() => spriteWebp(this.spriteSrc()));
}
