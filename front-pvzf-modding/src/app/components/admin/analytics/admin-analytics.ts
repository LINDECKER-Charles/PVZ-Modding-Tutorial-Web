import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  OnInit,
  PLATFORM_ID,
  computed,
  inject,
  signal,
} from '@angular/core';
import { CommonModule, isPlatformBrowser } from '@angular/common';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { forkJoin } from 'rxjs';
import { finalize } from 'rxjs/operators';
import { TranslateModule, TranslateService } from '@ngx-translate/core';

import { AdminRequest } from '../../../services/request/admin/admin-request';
import {
  AdminDistributions,
  AdminTraffic,
  ContentPoint,
  DailyCount,
  DistributionSlice,
  ReportsPoint,
} from '../../../models/admin/admin-stats.model';
import {
  BarItem,
  ChartSeriesDef,
  ChartTone,
  DonutSlice,
  MultiSeriesPoint,
} from '../charts/chart.types';
import { GroupBars } from '../charts/group-bars/group-bars';
import { Donut } from '../charts/donut/donut';
import { BarsH } from '../charts/bars-h/bars-h';

/** Fenêtre glissante (jours) applicable aux séries temporelles rebranchables. */
type Range = 14 | 30;

/** Table code BCP-47 → nom natif de langue (libellés non traduits, universels). */
const LANG_NAMES: Readonly<Record<string, string>> = {
  fr: 'Français',
  en: 'English',
  es: 'Español',
  de: 'Deutsch',
  it: 'Italiano',
  pt: 'Português',
  nl: 'Nederlands',
  pl: 'Polski',
  ru: 'Русский',
  uk: 'Українська',
  vi: 'Tiếng Việt',
  tr: 'Türkçe',
  ja: '日本語',
  ko: '한국어',
  zh: '中文',
  'zh-hans': '简体中文',
  'zh-hant': '繁體中文',
  ar: 'العربية',
  th: 'ไทย',
};

/** Tons par méthode HTTP (cohérents avec les pills `.m-*` de la charte). */
const METHOD_TONES: Readonly<Record<string, ChartTone>> = {
  GET: 'info',
  POST: 'success',
  PUT: 'accent',
  PATCH: 'warning',
  DELETE: 'danger',
};

/** Tons des statuts de compte (serveur : active|frozen|banned). */
const STATUS_TONES: Readonly<Record<string, ChartTone>> = {
  active: 'success',
  frozen: 'neutral',
  banned: 'danger',
};

/**
 * Vue `/admin/analytics` (fiche 36, étape 4) — tendances, distributions de
 * population et trafic API. Chargement signal-first via `forkJoin` (loading /
 * erreur), OnPush, zoneless, SSR-safe (aucune requête côté serveur). Le parent
 * mappe les DTOs serveur vers les structures présentationnelles des charts
 * (`MultiSeriesPoint`, `DonutSlice`, `BarItem`) et porte tous les libellés i18n.
 * Un sélecteur de plage (14 / 30 j) rebranche les séries temporelles.
 */
@Component({
  selector: 'app-admin-analytics',
  standalone: true,
  imports: [CommonModule, TranslateModule, GroupBars, Donut, BarsH],
  templateUrl: './admin-analytics.html',
  styleUrl: './admin-analytics.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AdminAnalytics implements OnInit {
  private readonly platformId = inject(PLATFORM_ID);
  private readonly admin = inject(AdminRequest);
  private readonly translate = inject(TranslateService);
  private readonly destroyRef = inject(DestroyRef);

  public readonly loading = signal(true);
  public readonly error = signal<string | null>(null);
  public readonly range = signal<Range>(14);

  public readonly rangeOptions: readonly Range[] = [14, 30];

  private readonly signups = signal<DailyCount[]>([]);
  private readonly content = signal<ContentPoint[]>([]);
  private readonly reports = signal<ReportsPoint[]>([]);
  private readonly distributions = signal<AdminDistributions | null>(null);
  private readonly traffic = signal<AdminTraffic | null>(null);

  // ===== Séries des barres groupées =========================================

  /** Définitions de séries « contenu » : commentaires (info) + sujets (accent). */
  public readonly contentSeries = computed<ChartSeriesDef[]>(() => [
    { key: 'comments', label: this.t('admin.charts.comments'), tone: 'info' },
    { key: 'topics', label: this.t('admin.charts.topics'), tone: 'accent' },
  ]);

  public readonly contentGroups = computed<MultiSeriesPoint[]>(() =>
    this.content().map((p) => ({
      label: this.dayLabel(p.day),
      values: [
        { key: 'comments', value: p.comments },
        { key: 'topics', value: p.topics },
      ],
    })),
  );

  /** Définitions de séries « signalements » : résolus (success) + ouverts (warning). */
  public readonly reportsSeries = computed<ChartSeriesDef[]>(() => [
    { key: 'resolved', label: this.t('admin.charts.resolved'), tone: 'success' },
    { key: 'open', label: this.t('admin.charts.open'), tone: 'warning' },
  ]);

  public readonly reportsGroups = computed<MultiSeriesPoint[]>(() =>
    this.reports().map((p) => ({
      label: this.dayLabel(p.day),
      values: [
        { key: 'resolved', value: p.resolved },
        { key: 'open', value: p.open },
      ],
    })),
  );

  // ===== Distributions ======================================================

  public readonly statusSlices = computed<DonutSlice[]>(() =>
    (this.distributions()?.statuses ?? []).map((s) => ({
      label: this.statusLabel(s.label),
      value: s.value,
      tone: STATUS_TONES[s.label] ?? 'neutral',
    })),
  );

  public readonly languageItems = computed<BarItem[]>(() =>
    (this.distributions()?.languages ?? [])
      .map((l) => ({ label: this.langName(l.label), value: l.value }))
      .sort((a, b) => b.value - a.value),
  );

  // ===== Trafic =============================================================

  public readonly methodSlices = computed<DonutSlice[]>(() =>
    (this.traffic()?.methods ?? []).map((m) => ({
      label: m.method,
      value: m.count,
      tone: METHOD_TONES[m.method.toUpperCase()] ?? 'neutral',
    })),
  );

  public readonly endpointItems = computed<BarItem[]>(() =>
    (this.traffic()?.topEndpoints ?? []).map((e) => ({
      label: e.path,
      value: e.hits,
      meta: e.method,
    })),
  );

  // ===== KPIs de tendance ===================================================

  public readonly signupsTotal = computed(() =>
    this.sum(this.signups().map((d) => d.value)),
  );

  /** Variation (%) seconde moitié vs première moitié de la fenêtre inscriptions. */
  public readonly signupsDelta = computed(() =>
    this.trendDelta(this.signups().map((d) => d.value)),
  );

  public readonly contentTotal = computed(() =>
    this.sum(this.content().map((p) => p.topics + p.comments)),
  );

  public readonly contentDelta = computed(() =>
    this.trendDelta(this.content().map((p) => p.topics + p.comments)),
  );

  public readonly reportsTotal = computed(() =>
    this.sum(this.reports().map((p) => p.open + p.resolved)),
  );

  public readonly reportsDelta = computed(() =>
    this.trendDelta(this.reports().map((p) => p.open + p.resolved)),
  );

  public readonly languagesCount = computed(() => this.languageItems().length);

  /** Langue dominante (nom natif) pour le sous-titre du KPI langues. */
  public readonly topLanguage = computed(() => this.languageItems()[0]?.label ?? '');

  // ===== États vides ========================================================

  public readonly contentEmpty = computed(() => this.contentTotal() === 0);
  public readonly reportsEmpty = computed(() => this.reportsTotal() === 0);
  public readonly statusEmpty = computed(
    () => this.sum(this.statusSlices().map((s) => s.value)) === 0,
  );
  public readonly languagesEmpty = computed(() => this.languageItems().length === 0);
  public readonly methodsEmpty = computed(
    () => this.sum(this.methodSlices().map((s) => s.value)) === 0,
  );
  public readonly endpointsEmpty = computed(() => this.endpointItems().length === 0);

  public ngOnInit(): void {
    if (!isPlatformBrowser(this.platformId)) return;
    this.reload();
  }

  /** (Re)charge l'ensemble des séries selon la plage courante. */
  public reload(): void {
    this.loading.set(true);
    this.error.set(null);

    const days = this.range();

    forkJoin({
      signups: this.admin.getStatsSignups(30),
      content: this.admin.getStatsContent(days),
      reports: this.admin.getStatsReports(days),
      distributions: this.admin.getStatsDistributions(),
      traffic: this.admin.getStatsTraffic(days),
    })
      .pipe(
        finalize(() => this.loading.set(false)),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe({
        next: (res) => {
          this.signups.set(res.signups);
          this.content.set(res.content);
          this.reports.set(res.reports);
          this.distributions.set(res.distributions);
          this.traffic.set(res.traffic);
        },
        error: () => this.error.set(this.t('admin.analytics.loadError')),
      });
  }

  public setRange(value: Range): void {
    if (this.range() === value) return;
    this.range.set(value);
    this.reload();
  }

  /** Classe pill méthode HTTP (`.m-GET`, …) pour la légende des endpoints. */
  public methodPillClass(method: string): string {
    return `method-pill m-${method.toUpperCase()}`;
  }

  // ===== Helpers privés =====================================================

  private t(key: string): string {
    return this.translate.instant(key);
  }

  private statusLabel(code: string): string {
    return STATUS_TONES[code] ? this.t(`admin.charts.status.${code}`) : code;
  }

  private langName(code: string): string {
    return LANG_NAMES[code.toLowerCase()] ?? code.toUpperCase();
  }

  /** Jour ISO `2026-06-09` → libellé court `09/06` pour l'axe X. */
  private dayLabel(iso: string): string {
    const [, m, d] = iso.split('-');
    return m && d ? `${d}/${m}` : iso;
  }

  private sum(values: number[]): number {
    return values.reduce((acc, v) => acc + (Number.isFinite(v) ? v : 0), 0);
  }

  /**
   * Tendance (%) : somme de la seconde moitié vs première moitié de la série.
   * Renvoie 0 si la base est nulle. Arrondi à l'entier, signé.
   */
  private trendDelta(values: number[]): number {
    if (values.length < 2) return 0;
    const mid = Math.floor(values.length / 2);
    const first = this.sum(values.slice(0, mid));
    const second = this.sum(values.slice(mid));
    if (first === 0) return 0;
    return Math.round(((second - first) / first) * 100);
  }
}
