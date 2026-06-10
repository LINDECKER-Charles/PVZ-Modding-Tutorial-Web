import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { TranslateService } from '@ngx-translate/core';

import { ChartSeriesDef, ChartTone, MultiSeriesPoint } from '../chart.types';
import { maxValue, niceMax, round, safeValue, scaleLinear } from '../chart-math';

const VIEW_W = 320;
const VIEW_H = 150;
const PAD_X = 8;
const PAD_TOP = 12;
const PAD_BOTTOM = 6;
const GROUP_GAP = 0.28; // fraction d'une largeur de groupe laissée entre groupes
const BAR_GAP = 2; // px entre barres d'un même groupe (espace utilisateur)
const GRID_LINES = 4;

interface RenderBar {
  x: number;
  y: number;
  width: number;
  height: number;
  tone: ChartTone;
}

interface RenderGroup {
  label: string;
  bars: RenderBar[];
}

/**
 * Barres groupées à N séries (ex. contenu = topics+comments ; signalements =
 * open+resolved). Rendu SVG pur, SSR-safe, axe Y auto-échelle commun aux séries.
 * Les définitions de séries (`series`) portent clé, libellé de légende et ton.
 */
@Component({
  selector: 'app-group-bars',
  standalone: true,
  templateUrl: './group-bars.html',
  styleUrl: './group-bars.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class GroupBars {
  /** Catégories porteuses des valeurs par série. */
  public readonly groups = input<MultiSeriesPoint[]>([]);
  /** Ordre/couleurs/libellés des séries (détermine aussi quelles clés tracer). */
  public readonly series = input<ChartSeriesDef[]>([]);
  /** Affiche la légende interne (swatch + libellé de série). */
  public readonly showLegend = input(true);
  /** Libellé a11y du parent ; si vide, un résumé est dérivé. */
  public readonly label = input('');

  protected readonly viewBox = `0 0 ${VIEW_W} ${VIEW_H}`;
  protected readonly baselineY = VIEW_H - PAD_BOTTOM;

  private readonly allValues = computed(() =>
    this.groups().flatMap((g) => g.values.map((v) => v.value)),
  );

  protected readonly axisMax = computed(() => niceMax(maxValue(this.allValues())));

  protected readonly hasData = computed(
    () => this.groups().length > 0 && this.series().length > 0,
  );

  protected readonly gridLines = computed<number[]>(() => {
    const lines: number[] = [];
    for (let i = 0; i <= GRID_LINES; i++) {
      lines.push(round(scaleLinear(i, 0, GRID_LINES, this.baselineY, PAD_TOP)));
    }
    return lines;
  });

  protected readonly renderGroups = computed<RenderGroup[]>(() => {
    const groups = this.groups();
    const series = this.series();
    const n = groups.length;
    if (n === 0 || series.length === 0) {
      return [];
    }
    const innerW = VIEW_W - PAD_X * 2;
    const innerH = this.baselineY - PAD_TOP;
    const max = this.axisMax();
    const groupW = innerW / n;
    const usableW = groupW * (1 - GROUP_GAP);
    const barW = Math.max(
      0,
      (usableW - BAR_GAP * (series.length - 1)) / series.length,
    );

    return groups.map((group, gi) => {
      const groupStart = PAD_X + groupW * gi + (groupW - usableW) / 2;
      const bars: RenderBar[] = series.map((def, si) => {
        const entry = group.values.find((v) => v.key === def.key);
        const value = safeValue(entry?.value ?? 0);
        const height = max > 0 ? (value / max) * innerH : 0;
        return {
          x: round(groupStart + si * (barW + BAR_GAP)),
          y: round(this.baselineY - height),
          width: round(barW),
          height: round(height),
          tone: def.tone,
        };
      });
      return { label: group.label, bars };
    });
  });

  private readonly translate = inject(TranslateService);

  protected readonly ariaLabel = computed(() => {
    const explicit = this.label().trim();
    if (!this.hasData()) {
      return explicit || this.translate.instant('admin.charts.emptyGroupBars');
    }
    const seriesLabels = this.series()
      .map((s) => s.label)
      .join(', ');
    const summary = `${this.groups().length} catégories, séries ${seriesLabels}`;
    return explicit ? `${explicit} : ${summary}` : summary;
  });

  protected toneClass(tone: ChartTone): string {
    return `tone-${tone}`;
  }
}
