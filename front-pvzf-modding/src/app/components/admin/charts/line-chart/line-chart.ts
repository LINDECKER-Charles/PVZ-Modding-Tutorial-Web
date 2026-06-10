import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { TranslateService } from '@ngx-translate/core';

import { ChartTone, SeriesPoint } from '../chart.types';
import {
  areaPath,
  maxIndex,
  maxValue,
  niceMax,
  polylinePoints,
  round,
  scaleLinear,
  seriesToPoints,
  sumValues,
} from '../chart-math';

/** Géométrie fixe du viewBox (responsive via width=100% + preserveAspectRatio). */
const VIEW_W = 320;
const VIEW_H = 160;
const PAD = 16;
const GRID_LINES = 4;

/**
 * Courbe d'évolution (ex. inscriptions sur 30 jours). Rendu SVG pur, SSR-safe.
 * Auto-échelle de l'axe Y (0..niceMax), gridlines discrètes, aire de remplissage
 * optionnelle, point de survol CSS-only.
 */
@Component({
  selector: 'app-line-chart',
  standalone: true,
  templateUrl: './line-chart.html',
  styleUrl: './line-chart.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class LineChart {
  /** Série temporelle. Tableau vide → état neutre (ligne au sol). */
  public readonly points = input<SeriesPoint[]>([]);
  /** Ton thémable de la courbe. */
  public readonly tone = input<ChartTone>('accent');
  /** Affiche l'aire sous la courbe. */
  public readonly fill = input(true);
  /** Libellé a11y du parent ; si vide, un résumé est dérivé des données. */
  public readonly label = input('');

  protected readonly viewBox = `0 0 ${VIEW_W} ${VIEW_H}`;
  protected readonly baselineY = VIEW_H - PAD;

  private readonly rawValues = computed(() => this.points().map((p) => p.value));

  protected readonly axisMax = computed(() => niceMax(maxValue(this.rawValues())));

  protected readonly coords = computed(() =>
    seriesToPoints(this.rawValues(), VIEW_W, VIEW_H, PAD, this.axisMax()),
  );

  protected readonly polyline = computed(() => polylinePoints(this.coords()));

  protected readonly area = computed(() =>
    this.fill() ? areaPath(this.coords(), this.baselineY) : '',
  );

  /** Lignes horizontales de la grille (positions Y). */
  protected readonly gridLines = computed<number[]>(() => {
    const lines: number[] = [];
    for (let i = 0; i <= GRID_LINES; i++) {
      lines.push(round(scaleLinear(i, 0, GRID_LINES, this.baselineY, PAD)));
    }
    return lines;
  });

  protected readonly hasData = computed(() => this.coords().length > 0);

  protected readonly toneClass = computed(() => `tone-${this.tone()}`);

  private readonly translate = inject(TranslateService);

  /** Résumé a11y : total + pic. Vide → message d'absence de données. */
  protected readonly ariaLabel = computed(() => {
    const explicit = this.label().trim();
    const pts = this.points();
    if (pts.length === 0) {
      return explicit || this.translate.instant('admin.charts.emptyLine');
    }
    const total = sumValues(this.rawValues());
    const peakIdx = maxIndex(this.rawValues());
    const peak = pts[peakIdx];
    const summary = this.translate.instant('admin.charts.lineSummary', { total, peak: peak.value, label: peak.label });
    return explicit ? `${explicit} : ${summary}` : this.translate.instant('admin.charts.lineEvolution', { count: pts.length, summary });
  });
}
