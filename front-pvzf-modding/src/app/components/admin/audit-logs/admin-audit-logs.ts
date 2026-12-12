import {ChangeDetectionStrategy, Component, DestroyRef, inject, OnInit, PLATFORM_ID, signal} from '@angular/core';
import {takeUntilDestroyed} from '@angular/core/rxjs-interop';
import { CommonModule, isPlatformBrowser } from '@angular/common';
import {ActivatedRoute, RouterModule} from '@angular/router';
import {FormsModule} from '@angular/forms';
import {HttpErrorResponse} from '@angular/common/http';
import {TranslateModule, TranslateService} from '@ngx-translate/core';
import {AdminRequest} from '../../../services/request/admin/admin-request';
import {AuditLogEntry, AuditLogQuery} from '../../../models/audit/audit-log.model';
import {RevealDirective} from '../../../directives/reveal.directive';
import {EmptyStateComponent} from '../../shared/empty-state/empty-state';
import {SelectComponent} from '../../shared/select/select.component';
import {literalOptions} from '../../shared/select/select-options';
import {finalize} from 'rxjs/operators';

type HttpMethod = 'POST' | 'PUT' | 'PATCH' | 'DELETE';

@Component({
  selector: 'app-admin-audit-logs',
  standalone: true,
  imports: [CommonModule, RouterModule, FormsModule, TranslateModule, RevealDirective, EmptyStateComponent, SelectComponent],
  templateUrl: './admin-audit-logs.html',
  styleUrl: './admin-audit-logs.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AdminAuditLogs implements OnInit {
  public readonly availableMethods: HttpMethod[] = ['POST', 'PUT', 'PATCH', 'DELETE'];
  public readonly pageSizeOptions: number[] = [25, 50, 100, 200];
  public readonly pageSizeSelectOptions = literalOptions(this.pageSizeOptions);

  public readonly entries = signal<AuditLogEntry[]>([]);
  public readonly hasMore = signal(false);
  public readonly loading = signal(true);
  public readonly error = signal<string | null>(null);

  public userIdFilter: number | null = null;
  public actionFilter = '';
  public methodsFilter: HttpMethod[] = [];
  public pathFilter = '';
  public ipFilter = '';
  public statusFilter: number | null = null;
  public fromFilter = '';
  public toFilter = '';

  public pageSize = 50;
  public pageIndex = 0;

  private readonly platformId = inject(PLATFORM_ID);
  private readonly adminRequest = inject(AdminRequest);
  private readonly route = inject(ActivatedRoute);
  private readonly translate = inject(TranslateService);
  private readonly destroyRef = inject(DestroyRef);

  public ngOnInit(): void {
    if (!isPlatformBrowser(this.platformId)) return;

    const userIdParam = this.route.snapshot.queryParamMap.get('userId');
    if (userIdParam) {
      const parsed = Number(userIdParam);
      if (!Number.isNaN(parsed)) this.userIdFilter = parsed;
    }

    this.fetch();
  }

  public search(): void {
    this.pageIndex = 0;
    this.fetch();
  }

  public resetFilters(): void {
    this.userIdFilter = null;
    this.actionFilter = '';
    this.methodsFilter = [];
    this.pathFilter = '';
    this.ipFilter = '';
    this.statusFilter = null;
    this.fromFilter = '';
    this.toFilter = '';
    this.search();
  }

  public toggleMethod(method: HttpMethod): void {
    const idx = this.methodsFilter.indexOf(method);
    if (idx >= 0) this.methodsFilter.splice(idx, 1);
    else this.methodsFilter.push(method);
  }

  public isMethodSelected(method: HttpMethod): boolean {
    return this.methodsFilter.includes(method);
  }

  public onPageSizeChange(): void {
    this.pageIndex = 0;
    this.fetch();
  }

  public previousPage(): void {
    if (this.pageIndex <= 0 || this.loading()) return;
    this.pageIndex--;
    this.fetch();
  }

  public nextPage(): void {
    if (!this.hasMore() || this.loading()) return;
    this.pageIndex++;
    this.fetch();
  }

  public statusClass(status?: number | null): string {
    if (status == null) return 'status-pill-off';
    if (status >= 500) return 'status-pill-danger';
    if (status >= 400) return 'status-pill-warning';
    return '';
  }

  /**
   * Exporte les entrées actuellement chargées au format JSON Lines (.jsonl).
   * Une ligne JSON par entrée ; nommage du fichier dérivé de l'intervalle filtré.
   * Aucune relecture serveur : sérialisation client de la page courante.
   */
  public exportJsonl(): void {
    if (!isPlatformBrowser(this.platformId)) return;
    const rows = this.entries();
    if (!rows.length) return;

    const lines = rows
      .map((e) =>
        JSON.stringify({
          ts: e.ts,
          action: e.action,
          userId: e.userId ?? null,
          method: e.method ?? null,
          path: e.path ?? null,
          status: e.status ?? null,
          ip: e.ip ?? null,
        }),
      )
      .join('\n');

    const blob = new Blob([lines], { type: 'application/x-ndjson' });
    const url = URL.createObjectURL(blob);
    const suffix = `${this.fromFilter ? '-' + this.fromFilter.slice(0, 10) : ''}${this.toFilter ? '_' + this.toFilter.slice(0, 10) : ''}`;
    const link = document.createElement('a');
    link.href = url;
    link.download = `audit-export${suffix}.jsonl`;
    document.body.appendChild(link);
    link.click();
    link.remove();
    URL.revokeObjectURL(url);
  }

  private fetch(): void {
    this.loading.set(true);
    this.error.set(null);

    const query: AuditLogQuery = {
      limit: this.pageSize,
      offset: this.pageIndex * this.pageSize,
    };
    if (this.userIdFilter != null) query.userId = this.userIdFilter;
    if (this.actionFilter.trim()) query.action = this.actionFilter.trim();
    if (this.methodsFilter.length) query.methods = [...this.methodsFilter];
    if (this.pathFilter.trim()) query.path = this.pathFilter.trim();
    if (this.ipFilter.trim()) query.ip = this.ipFilter.trim();
    if (this.statusFilter != null) query.status = this.statusFilter;
    if (this.fromFilter) query.from = new Date(this.fromFilter).toISOString();
    if (this.toFilter) query.to = new Date(this.toFilter).toISOString();

    this.adminRequest.getAuditLogs(query)
      .pipe(finalize(() => this.loading.set(false)), takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (page) => {
          this.entries.set(page.entries);
          this.hasMore.set(page.hasMore);
        },
        error: (err: HttpErrorResponse) => {
          const payload = err.error as { message?: string } | null;
          this.error.set(payload?.message ?? this.translate.instant('admin.auditLogs.loadError'));
          this.entries.set([]);
          this.hasMore.set(false);
        }
      });
  }
}
