import {
  ChangeDetectionStrategy,
  Component,
  computed,
  DestroyRef,
  inject,
  OnInit,
  PLATFORM_ID,
  signal,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { DatePipe, isPlatformBrowser } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { TranslateModule, TranslateService } from '@ngx-translate/core';
import { Subscription, timer } from 'rxjs';
import { finalize, switchMap, takeWhile } from 'rxjs/operators';
import { BackupRequest } from '../../../services/request/admin/backup-request';
import { BackupFreshness, BackupStatus } from '../../../models/admin/backups.model';
import { formatBytes } from '../../../services/utils/format-bytes';
import { AdminPanel } from '../admin-dashboard/components/admin-panel/admin-panel';

/** Ton d'un indicateur : liseré KPI et pastille de statut. */
type Tone = 'success' | 'warning' | 'danger' | 'info';

/**
 * Onglet Sauvegardes (SUPER_ADMIN) : fraîcheur de la dernière copie hors hôte de la base et
 * des médias, instantané à la demande suivi jusqu'à sa fin, archives du bucket et journal de
 * la passe nocturne d'infra-vps. Ni téléchargement ni restauration : runbook hors interface.
 */
@Component({
  selector: 'app-admin-backups',
  standalone: true,
  imports: [DatePipe, TranslateModule, AdminPanel],
  templateUrl: './admin-backups.html',
  styleUrl: './admin-backups.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AdminBackups implements OnInit {
  /** Intervalle de suivi d'une passe en cours. */
  public static readonly POLL_MS = 3000;

  public readonly status = signal<BackupStatus | null>(null);
  public readonly loading = signal(true);
  public readonly error = signal<string | null>(null);
  public readonly triggering = signal(false);
  public readonly notice = signal<{ tone: 'success' | 'danger'; text: string } | null>(null);

  public readonly running = computed(() => this.status()?.run.running ?? false);
  public readonly canTrigger = computed(
    () => (this.status()?.configured ?? false) && !this.running() && !this.triggering(),
  );
  /** Cartes de fraîcheur : base (infra-vps ou instantané) puis médias (application). */
  public readonly freshnessCards = computed(() => {
    const s = this.status();
    return s
      ? [
          { label: 'admin.backups.database', f: s.database },
          { label: 'admin.backups.media', f: s.media },
        ]
      : [];
  });
  public readonly lastRunTone = computed<Tone>(() => {
    const run = this.status()?.run;
    if (run?.running) return 'info';
    if (!run?.lastRun) return 'warning';
    return run.lastRun.succeeded ? 'success' : 'danger';
  });

  public readonly formatBytes = formatBytes;

  private readonly platformId = inject(PLATFORM_ID);
  private readonly request = inject(BackupRequest);
  private readonly translate = inject(TranslateService);
  private readonly destroyRef = inject(DestroyRef);

  private poll: Subscription | null = null;
  /** Vrai quand la passe suivie a été lancée depuis cet onglet : son issue est annoncée. */
  private awaitingOwnRun = false;

  public ngOnInit(): void {
    if (!isPlatformBrowser(this.platformId)) return;
    this.load();
  }

  public load(): void {
    this.loading.set(true);
    this.error.set(null);
    this.request
      .getStatus()
      .pipe(
        finalize(() => this.loading.set(false)),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe({
        next: (status) => {
          this.status.set(status);
          if (status.run.running) this.followRun();
        },
        error: () => this.error.set(this.translate.instant('admin.backups.loadError')),
      });
  }

  public trigger(): void {
    if (!this.canTrigger()) return;
    this.triggering.set(true);
    this.notice.set(null);
    this.request
      .runSnapshot()
      .pipe(
        finalize(() => this.triggering.set(false)),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe({
        next: (run) => {
          this.status.update((s) => (s ? { ...s, run: { ...run, lastRun: s.run.lastRun } } : s));
          this.awaitingOwnRun = true;
          this.followRun();
        },
        error: (err: HttpErrorResponse) => {
          const key = err.status === 409 ? 'admin.backups.snapshotBusy' : 'admin.backups.snapshotError';
          this.notice.set({ tone: 'danger', text: this.translate.instant(key) });
        },
      });
  }

  /** Ton d'une fraîcheur : retard = danger, jamais sauvegardé = avertissement. */
  public freshnessTone(freshness: BackupFreshness): Tone {
    if (!freshness.lastSuccessAt) return 'warning';
    return freshness.late ? 'danger' : 'success';
  }

  /** Recharge l'état toutes les POLL_MS tant que la passe tourne, puis annonce son issue. */
  private followRun(): void {
    this.poll?.unsubscribe();
    this.poll = timer(AdminBackups.POLL_MS, AdminBackups.POLL_MS)
      .pipe(
        switchMap(() => this.request.getStatus()),
        takeWhile((status) => status.run.running, true),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe({
        next: (status) => {
          this.status.set(status);
          if (!status.run.running) this.announce(status);
        },
        error: () => this.error.set(this.translate.instant('admin.backups.loadError')),
      });
  }

  private announce(status: BackupStatus): void {
    if (!this.awaitingOwnRun) return;
    this.awaitingOwnRun = false;
    const last = status.run.lastRun;
    if (!last) return;
    this.notice.set(
      last.succeeded
        ? { tone: 'success', text: this.translate.instant('admin.backups.snapshotDone') }
        : {
            tone: 'danger',
            text: this.translate.instant('admin.backups.snapshotFailed', { error: last.error ?? '' }),
          },
    );
  }
}
