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
import { RouterLink } from '@angular/router';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { finalize } from 'rxjs/operators';
import { firstValueFrom } from 'rxjs';
import { TranslateModule, TranslateService } from '@ngx-translate/core';

import { ModerationService } from '../../../services/request/moderation/moderation.service';
import { ToastService } from '../../../services/toaster/toast.service';
import {
  ReportItem,
  ReportStatus,
  ReportTargetType,
} from '../../../models/moderation/moderation.model';
import { UserPreview } from '../../../models/user/friend.model';
import { LocLinkPipe } from '../../../pipes/loc-link.pipe';
import { ModerationModalComponent } from '../../shared/moderation-modal/moderation-modal';
import { PaginationComponent } from '../../shared/pagination/pagination';
import { EmptyStateComponent } from '../../shared/empty-state/empty-state';
import { SelectComponent } from '../../shared/select/select.component';
import { keyedOptions } from '../../shared/select/select-options';

/** Valeur de filtre : un type/statut précis ou `'all'` (pas de filtre serveur). */
type TypeFilter = ReportTargetType | 'all';
type StatusFilter = ReportStatus | 'all';

/** Action de traitement en attente de confirmation dans la modale. */
type PendingAction = { report: ReportItem; kind: 'resolve' | 'reject' } | null;

/**
 * Page `/admin/reports` (MODÉRATEUR+) : file unifiée des signalements.
 * Filtres type/statut + pagination ; navigation vers la cible ; résolution/rejet
 * via modale (note optionnelle). Signal-first / OnPush / SSR-safe.
 */
@Component({
  selector: 'app-admin-reports',
  standalone: true,
  imports: [
    CommonModule,
    RouterLink,
    TranslateModule,
    LocLinkPipe,
    ModerationModalComponent,
    PaginationComponent,
    EmptyStateComponent,
    SelectComponent,
  ],
  templateUrl: './admin-reports.html',
  styleUrl: './admin-reports.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AdminReports implements OnInit {
  private static readonly PAGE_SIZE = 20;

  private readonly platformId = inject(PLATFORM_ID);
  private readonly moderation = inject(ModerationService);
  private readonly toaster = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly destroyRef = inject(DestroyRef);

  public readonly loading = signal(true);
  public readonly error = signal<string | null>(null);
  public readonly reports = signal<ReportItem[]>([]);
  public readonly total = signal(0);
  public readonly page = signal(1);

  public readonly typeFilter = signal<TypeFilter>('all');
  public readonly statusFilter = signal<StatusFilter>('open');

  /** Action en cours de confirmation (modale note) + verrou d'envoi. */
  public readonly pendingAction = signal<PendingAction>(null);
  public readonly processing = signal(false);

  public readonly typeOptions = keyedOptions<TypeFilter>(['all', 'topic', 'comment', 'message'], 'admin.reports.type.');
  public readonly statusOptions = keyedOptions<StatusFilter>(['all', 'open', 'resolved', 'rejected'], 'admin.reports.status.');

  public readonly pageSize = AdminReports.PAGE_SIZE;
  public readonly totalPages = computed(() =>
    Math.max(1, Math.ceil(this.total() / AdminReports.PAGE_SIZE)),
  );
  public readonly isEmpty = computed(() => !this.loading() && this.reports().length === 0);
  public readonly rangeFrom = computed(() =>
    this.total() === 0 ? 0 : (this.page() - 1) * AdminReports.PAGE_SIZE + 1,
  );
  public readonly rangeTo = computed(() =>
    Math.min(this.page() * AdminReports.PAGE_SIZE, this.total()),
  );

  public ngOnInit(): void {
    if (!isPlatformBrowser(this.platformId)) return;
    this.reload();
  }

  public reload(): void {
    this.loading.set(true);
    this.error.set(null);

    const status = this.statusFilter();
    const type = this.typeFilter();

    this.moderation
      .getReports(
        this.page(),
        AdminReports.PAGE_SIZE,
        status === 'all' ? undefined : status,
        type === 'all' ? undefined : type,
      )
      .pipe(
        finalize(() => this.loading.set(false)),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe({
        next: (result) => {
          this.reports.set(result.items);
          this.total.set(result.total);
        },
        error: () => this.error.set(this.translate.instant('admin.reports.loadError')),
      });
  }

  public setTypeFilter(value: TypeFilter): void {
    if (this.typeFilter() === value) return;
    this.typeFilter.set(value);
    this.page.set(1);
    this.reload();
  }

  public setStatusFilter(value: StatusFilter): void {
    if (this.statusFilter() === value) return;
    this.statusFilter.set(value);
    this.page.set(1);
    this.reload();
  }

  public goToPage(page: number): void {
    if (page < 1 || page > this.totalPages() || page === this.page()) return;
    this.page.set(page);
    this.reload();
  }

  // --- Navigation vers la cible ---------------------------------------------

  /** Commandes routeur localisées (via LocLinkPipe) selon le type de cible. */
  public targetCommands(report: ReportItem): unknown[] | null {
    const link = report.targetLink;
    if (!link) return null;
    switch (report.targetType) {
      case 'topic':
        return ['/forum', link];
      case 'comment': {
        // `{slugTopic}#comment-{id}` -> on route sur le slug, l'ancre est passée via fragment.
        const slug = link.split('#')[0];
        return ['/forum', slug];
      }
      case 'message':
        return ['/messages', link];
      default:
        return null;
    }
  }

  /** Fragment d'ancre pour un commentaire (`comment-{id}`), sinon undefined. */
  public targetFragment(report: ReportItem): string | undefined {
    if (report.targetType !== 'comment' || !report.targetLink) return undefined;
    return report.targetLink.split('#')[1] || undefined;
  }

  // --- Traitement ------------------------------------------------------------

  public openResolve(report: ReportItem): void {
    this.pendingAction.set({ report, kind: 'resolve' });
  }

  public openReject(report: ReportItem): void {
    this.pendingAction.set({ report, kind: 'reject' });
  }

  public cancelAction(): void {
    if (this.processing()) return;
    this.pendingAction.set(null);
  }

  public modalTitle(): string {
    const action = this.pendingAction();
    if (!action) return '';
    return this.translate.instant(
      action.kind === 'resolve' ? 'admin.reports.resolveTitle' : 'admin.reports.rejectTitle',
    );
  }

  public modalConfirmLabel(): string {
    const action = this.pendingAction();
    if (!action) return '';
    return this.translate.instant(
      action.kind === 'resolve' ? 'admin.reports.resolve' : 'admin.reports.reject',
    );
  }

  public async confirmAction(note: string): Promise<void> {
    const action = this.pendingAction();
    if (!action || this.processing()) return;

    this.processing.set(true);
    const trimmed = note.trim() || undefined;
    const call$ =
      action.kind === 'resolve'
        ? this.moderation.resolveReport(action.report.id, trimmed)
        : this.moderation.rejectReport(action.report.id, trimmed);

    try {
      await firstValueFrom(call$);
      this.toaster.success(
        this.translate.instant(
          action.kind === 'resolve' ? 'admin.reports.resolveSuccess' : 'admin.reports.rejectSuccess',
        ),
      );
      this.pendingAction.set(null);
      this.afterMutation();
    } catch (err: unknown) {
      const message =
        (err as { error?: { message?: string } })?.error?.message ??
        this.translate.instant('admin.reports.actionError');
      this.toaster.error(message);
    } finally {
      this.processing.set(false);
    }
  }

  /**
   * Recharge après traitement, en reculant d'une page si on vient de vider la dernière.
   * Évite l'écran vide trompeur sur une page > 1 qui ne contient plus d'items.
   */
  private afterMutation(): void {
    if (this.reports().length === 1 && this.page() > 1) {
      this.page.update((p) => p - 1);
    }
    this.reload();
  }

  // --- Helpers d'affichage ---------------------------------------------------

  public reporterName(reporter: UserPreview): string {
    return reporter.username?.trim() || reporter.slug;
  }

  public trackReport(_i: number, report: ReportItem): number {
    return report.id;
  }
}
