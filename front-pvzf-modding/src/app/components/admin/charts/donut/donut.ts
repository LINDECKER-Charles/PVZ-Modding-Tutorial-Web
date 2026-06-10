import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { TranslateService } from '@ngx-translate/core';

import { ChartTone, DonutSlice } from '../chart.types';
import { donutSegments, percentOf, round, sumValues } from '../chart-math';

const VIEW = 120;
const RADIUS = 48;
const STROKE = 18;
const CIRCUMFERENCE = 2 * Math.PI * RADIUS;

interface RenderSlice {
  label: string;
  tone: ChartTone;
  value: number;
  percent: number;
  dash: number;
  gap: number;
  offset: number;
}

/**
 * Donut de répartition (rôles, statuts, types de fichiers, méthodes). Anneau SVG
 * dessiné via `stroke-dasharray` sur des `<circle>` superposés, SSR-safe. Trou
 * central affichant un total (calculé ou passé en `centerLabel`). Légende interne
 * optionnelle (`showLegend`) — sinon le parent rend sa propre légende à partir
 * des mêmes `slices`.
 */
@Component({
  selector: 'app-donut',
  standalone: true,
  templateUrl: './donut.html',
  styleUrl: './donut.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Donut {
  /** Parts du donut. Tableau vide ou total nul → anneau « piste » neutre. */
  public readonly slices = input<DonutSlice[]>([]);
  /** Texte central ; si vide, affiche le total numérique des parts. */
  public readonly centerLabel = input('');
  /** Sous-titre central optionnel (ex. libellé « total » localisé). */
  public readonly centerCaption = input('');
  /** Affiche la légende interne (label + %). */
  public readonly showLegend = input(false);
  /** Libellé a11y du parent ; si vide, un résumé par part est dérivé. */
  public readonly label = input('');

  protected readonly viewBox = `0 0 ${VIEW} ${VIEW}`;
  protected readonly center = VIEW / 2;
  protected readonly radius = RADIUS;
  protected readonly strokeWidth = STROKE;

  protected readonly total = computed(() => sumValues(this.slices().map((s) => s.value)));

  protected readonly hasData = computed(() => this.total() > 0);

  protected readonly centerText = computed(() => {
    const explicit = this.centerLabel().trim();
    return explicit !== '' ? explicit : String(this.total());
  });

  protected readonly renderSlices = computed<RenderSlice[]>(() => {
    const slices = this.slices();
    const segments = donutSegments(
      slices.map((s) => s.value),
      CIRCUMFERENCE,
    );
    return segments
      .filter((seg) => seg.fraction > 0)
      .map((seg) => {
        const slice = slices[seg.index];
        return {
          label: slice.label,
          tone: slice.tone,
          value: seg.value,
          percent: percentOf(seg.value, this.total()),
          dash: round(seg.dash),
          gap: round(CIRCUMFERENCE - seg.dash),
          offset: round(seg.offset),
        };
      });
  });

  private readonly translate = inject(TranslateService);

  /** Résumé a11y : « label X% » pour chaque part. */
  protected readonly ariaLabel = computed(() => {
    const explicit = this.label().trim();
    if (!this.hasData()) {
      return explicit || this.translate.instant('admin.charts.emptyDonut');
    }
    const parts = this.renderSlices()
      .map((s) => `${s.label} ${s.percent}%`)
      .join(', ');
    return explicit ? `${explicit} : ${parts}` : this.translate.instant('admin.charts.donutSummary', { parts });
  });

  protected toneClass(tone: ChartTone): string {
    return `tone-${tone}`;
  }
}
