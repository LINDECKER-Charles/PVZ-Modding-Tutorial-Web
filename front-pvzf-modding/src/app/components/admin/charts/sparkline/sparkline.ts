import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { TranslateService } from '@ngx-translate/core';

import { ChartTone } from '../chart.types';
import {
  areaPath,
  maxValue,
  niceMax,
  polylinePoints,
  seriesToPoints,
} from '../chart-math';

const VIEW_W = 100;
const VIEW_H = 28;
const PAD = 2;

/**
 * Mini-courbe compacte sans axes, pour cartes KPI d'overview. Très légère, SVG
 * pur, SSR-safe. Le résumé a11y reste minimal (les KPI portent déjà leur
 * libellé) ; le parent peut surcharger via `label`.
 */
@Component({
  selector: 'app-sparkline',
  standalone: true,
  templateUrl: './sparkline.html',
  styleUrl: './sparkline.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Sparkline {
  /** Valeurs brutes. Vide ou max=0 → ligne plate au sol. */
  public readonly values = input<number[]>([]);
  /** Ton thémable. */
  public readonly tone = input<ChartTone>('accent');
  /** Affiche l'aplat sous la courbe. */
  public readonly fill = input(true);
  /** Libellé a11y du parent (souvent vide : le KPI porte déjà le sens). */
  public readonly label = input('');

  protected readonly viewBox = `0 0 ${VIEW_W} ${VIEW_H}`;
  protected readonly baselineY = VIEW_H - PAD;

  private readonly axisMax = computed(() => niceMax(maxValue(this.values())));

  protected readonly coords = computed(() =>
    seriesToPoints(this.values(), VIEW_W, VIEW_H, PAD, this.axisMax()),
  );

  protected readonly polyline = computed(() => polylinePoints(this.coords()));

  protected readonly area = computed(() =>
    this.fill() ? areaPath(this.coords(), this.baselineY) : '',
  );

  protected readonly hasData = computed(() => this.coords().length > 0);

  protected readonly toneClass = computed(() => `tone-${this.tone()}`);

  private readonly translate = inject(TranslateService);

  protected readonly ariaLabel = computed(() => {
    const explicit = this.label().trim();
    if (explicit) {
      return explicit;
    }
    return this.hasData() ? this.translate.instant('admin.charts.trend') : this.translate.instant('admin.charts.trendEmpty');
  });
}
