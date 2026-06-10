import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { TranslateService } from '@ngx-translate/core';

import { BarItem, ChartTone } from '../chart.types';
import { maxValue, percentOf, safeValue, truncateLabel } from '../chart-math';

interface RenderBar {
  label: string;
  full: string;
  value: number;
  meta?: string;
  /** Largeur relative [0..100] vs. valeur max. */
  width: number;
}

/**
 * Barres horizontales (langues, top endpoints…). Largeur proportionnelle à la
 * valeur max. Affiche label + valeur (+ `meta`, ex. méthode HTTP). Labels longs
 * tronqués (le libellé complet reste en `title`). Rendu HTML/CSS plutôt que SVG :
 * meilleure typographie et troncature native, tout en restant SSR-safe et
 * tokenisé (aucune mesure DOM, largeurs calculées en TS).
 */
@Component({
  selector: 'app-bars-h',
  standalone: true,
  templateUrl: './bars-h.html',
  styleUrl: './bars-h.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class BarsH {
  /** Éléments à tracer. Tableau vide → état neutre (aucune barre). */
  public readonly items = input<BarItem[]>([]);
  /** Ton thémable commun aux barres. */
  public readonly tone = input<ChartTone>('accent');
  /** Longueur max d'un libellé avant troncature. */
  public readonly maxLabel = input(28);
  /** Libellé a11y du parent ; si vide, un résumé est dérivé. */
  public readonly label = input('');

  protected readonly max = computed(() => maxValue(this.items().map((i) => i.value)));

  protected readonly hasData = computed(() => this.items().length > 0);

  protected readonly toneClass = computed(() => `tone-${this.tone()}`);

  protected readonly rows = computed<RenderBar[]>(() => {
    const max = this.max();
    return this.items().map((item) => {
      const value = safeValue(item.value);
      return {
        label: truncateLabel(item.label, this.maxLabel()),
        full: item.label,
        value,
        meta: item.meta,
        width: max > 0 ? percentOf(value, max) : 0,
      };
    });
  });

  private readonly translate = inject(TranslateService);

  protected readonly ariaLabel = computed(() => {
    const explicit = this.label().trim();
    const items = this.items();
    if (items.length === 0) {
      return explicit || this.translate.instant('admin.charts.emptyBarsH');
    }
    const summary = items
      .map((i) => `${i.meta ? i.meta + ' ' : ''}${i.label} ${safeValue(i.value)}`)
      .join(', ');
    return explicit ? `${explicit} : ${summary}` : summary;
  });
}
