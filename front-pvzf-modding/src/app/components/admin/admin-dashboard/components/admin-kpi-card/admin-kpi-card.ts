import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';

import { spriteAvif, spriteWebp } from '../../../../../services/utils/sprite-derivatives';

/** Ton sémantique du liseré KPI (mappé sur les modificateurs charte `.adm-kpi.is-*`). */
export type AdminKpiTone = 'accent' | 'success' | 'warning' | 'danger' | 'info';

/**
 * Carte KPI d'overview alignée sur la charte admin (`.adm-kpi`). L'icône est un
 * sprite PvZ (`public/assets/pvzf/<sprite>.png`, décoratif `alt=""`). Le contenu
 * secondaire (sous-libellé : delta, ratio…) est projeté via `[sub]` pour rester
 * riche (pills/spans) tout en gardant le composant agnostique.
 */
@Component({
  selector: 'app-admin-kpi-card',
  standalone: true,
  templateUrl: './admin-kpi-card.html',
  styleUrl: './admin-kpi-card.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AdminKpiCard {
  /** Libellé du KPI (déjà traduit par le parent). */
  public readonly label = input.required<string>();
  /** Valeur principale formatée (déjà traduite/formatée par le parent). */
  public readonly value = input.required<string>();
  /** Sprite PvZ décoratif (nom de fichier sans extension, ex. `plant`). */
  public readonly sprite = input<string | null>(null);
  /** Ton du liseré accent. */
  public readonly tone = input<AdminKpiTone>('accent');

  protected readonly spriteSrc = computed(() => {
    const name = this.sprite();
    return name ? `assets/pvzf/${name}.png` : null;
  });
  protected readonly spriteAvifSrc = computed(() => spriteAvif(this.spriteSrc()));
  protected readonly spriteWebpSrc = computed(() => spriteWebp(this.spriteSrc()));

  protected readonly toneClass = computed(() =>
    this.tone() === 'accent' ? '' : `is-${this.tone()}`,
  );
}
