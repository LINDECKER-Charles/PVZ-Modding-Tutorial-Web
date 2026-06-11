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
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { CommonModule, isPlatformBrowser } from '@angular/common';
import { RouterModule } from '@angular/router';
import { TranslateModule, TranslateService } from '@ngx-translate/core';
import { forkJoin } from 'rxjs';

import { AdminRequest } from '../../../services/request/admin/admin-request';
import { UserModel } from '../../../models/user/user.model';
import {
  AdminOverviewStats,
  DailyCount,
  DistributionSlice,
} from '../../../models/admin/admin-stats.model';
import { ChartTone, DonutSlice, SeriesPoint } from '../charts/chart.types';
import { LineChart } from '../charts/line-chart/line-chart';
import { Donut } from '../charts/donut/donut';
import { AdminKpiCard } from './components/admin-kpi-card/admin-kpi-card';
import { AdminPanel } from './components/admin-panel/admin-panel';
import { RevealDirective } from '../../../directives/reveal.directive';
import { LocLinkPipe } from '../../../pipes/loc-link.pipe';
import { PvzfSpriteComponent } from '../../shared/pvzf-sprite/pvzf-sprite';
import { PvzfSpriteName } from '../../shared/pvzf-sprite/pvzf-sprites';

/** Puce « État de la plateforme » (santé back-end). */
interface HealthChip {
  label: string;
  value: string;
  sprite: PvzfSpriteName;
  tone: 'good' | 'warn';
}

/** Ton donut par rôle serveur (`user|moddeur|admin`), avec repli neutre. */
const ROLE_TONES: Record<string, ChartTone> = {
  user: 'success',
  moddeur: 'info',
  admin: 'warning',
};

const RECENT_SAMPLE_SIZE = 6;

@Component({
  selector: 'app-admin-dashboard',
  standalone: true,
  imports: [
    CommonModule,
    RouterModule,
    TranslateModule,
    LineChart,
    Donut,
    AdminKpiCard,
    AdminPanel,
    RevealDirective,
    LocLinkPipe,
    PvzfSpriteComponent,
  ],
  templateUrl: './admin-dashboard.html',
  styleUrl: './admin-dashboard.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AdminDashboard implements OnInit {
  public readonly loading = signal(true);
  public readonly error = signal(false);

  public readonly overview = signal<AdminOverviewStats | null>(null);
  public readonly recentUsers = signal<UserModel[]>([]);

  private readonly signups = signal<DailyCount[]>([]);
  private readonly roleDist = signal<DistributionSlice[]>([]);

  private readonly platformId = inject(PLATFORM_ID);
  private readonly adminRequest = inject(AdminRequest);
  private readonly translate = inject(TranslateService);
  private readonly destroyRef = inject(DestroyRef);

  /** Série d'inscriptions mappée pour `app-line-chart` (jour du mois en abscisse). */
  public readonly signupPoints = computed<SeriesPoint[]>(() =>
    this.signups().map((d) => ({ label: this.dayLabel(d.day), value: d.value })),
  );

  /** Total d'inscriptions sur la fenêtre (badge d'en-tête). */
  public readonly signupsTotal = computed(() =>
    this.signups().reduce((sum, d) => sum + d.value, 0),
  );

  /** Parts du donut de rôles (label serveur → i18n, ton dédié). */
  public readonly roleSlices = computed<DonutSlice[]>(() =>
    this.roleDist().map((slice) => ({
      label: this.translate.instant(`admin.charts.roles.${slice.label}`),
      value: slice.value,
      tone: ROLE_TONES[slice.label] ?? 'neutral',
    })),
  );

  /** Puces de santé plateforme depuis l'overview. */
  public readonly healthChips = computed<HealthChip[]>(() => {
    const o = this.overview();
    if (!o) return [];
    return [
      { label: this.t('health.online'), value: this.fmtN(o.onlineNow), sprite: 'plant', tone: 'good' },
      { label: this.t('health.topics'), value: this.fmtN(o.topics), sprite: 'bubble', tone: 'good' },
      { label: this.t('health.comments'), value: this.fmtN(o.comments), sprite: 'brain', tone: 'good' },
      {
        label: this.t('health.reportsOpen'),
        value: this.fmtN(o.reportsOpen),
        sprite: 'warning',
        tone: o.reportsOpen > 0 ? 'warn' : 'good',
      },
      { label: this.t('health.storage'), value: `${o.storageMo} Mo`, sprite: 'paper', tone: 'good' },
    ];
  });

  public ngOnInit(): void {
    // SSR : pas de fetch (les requêtes admin exigent un contexte authentifié
    // navigateur) ; le rendu reste sur l'état « chargement ».
    if (!isPlatformBrowser(this.platformId)) return;

    forkJoin({
      overview: this.adminRequest.getStatsOverview(),
      signups: this.adminRequest.getStatsSignups(30),
      distributions: this.adminRequest.getStatsDistributions(),
      recent: this.adminRequest.getUsers(RECENT_SAMPLE_SIZE, 0),
    })
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: ({ overview, signups, distributions, recent }) => {
          this.overview.set(overview);
          this.signups.set(signups);
          this.roleDist.set(distributions.roles);
          this.recentUsers.set(recent.items);
          this.loading.set(false);
        },
        error: () => {
          this.error.set(true);
          this.loading.set(false);
        },
      });
  }

  /** Formatage compact d'un entier (séparateurs de milliers locaux). */
  public fmtN(value: number): string {
    return new Intl.NumberFormat().format(value);
  }

  /** Classe de pill de rôle (charte) depuis le rôle serveur (casse haute). */
  public roleClass(role: string): string {
    const r = (role || '').toUpperCase();
    if (r === 'ADMIN' || r === 'SUPER_ADMIN' || r === 'MODERATEUR') return 'role-admin';
    if (r === 'MODDEUR') return 'role-moddeur';
    return 'role-user';
  }

  /** Clé i18n du libellé de rôle (charts.roles.*) depuis le rôle serveur. */
  public roleLabelKey(role: string): string {
    const r = (role || '').toUpperCase();
    if (r === 'ADMIN' || r === 'SUPER_ADMIN' || r === 'MODERATEUR') return 'admin.charts.roles.admin';
    if (r === 'MODDEUR') return 'admin.charts.roles.moddeur';
    return 'admin.charts.roles.user';
  }

  private t(suffix: string): string {
    return this.translate.instant(`admin.overview.${suffix}`);
  }

  /** Extrait le quantième (« 9 ») d'une date ISO `YYYY-MM-DD` pour l'abscisse. */
  private dayLabel(iso: string): string {
    const day = iso.slice(8, 10);
    return day.startsWith('0') ? day.slice(1) : day;
  }
}
