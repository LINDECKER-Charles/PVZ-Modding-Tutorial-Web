import {Component, inject, OnInit, PLATFORM_ID} from '@angular/core';
import {CommonModule, isPlatformBrowser} from '@angular/common';
import {ActivatedRoute, RouterModule} from '@angular/router';
import {FormsModule} from '@angular/forms';
import {HttpErrorResponse} from '@angular/common/http';
import {TranslateModule, TranslateService} from '@ngx-translate/core';
import {AdminRequest} from '../../../services/request/admin/admin-request';
import {AuditLogEntry, AuditLogQuery} from '../../../models/audit/audit-log.model';
import {RevealDirective} from '../../../directives/reveal.directive';
import {finalize} from 'rxjs/operators';

type HttpMethod = 'POST' | 'PUT' | 'PATCH' | 'DELETE';

@Component({
  selector: 'app-admin-audit-logs',
  standalone: true,
  imports: [CommonModule, RouterModule, FormsModule, TranslateModule, RevealDirective],
  templateUrl: './admin-audit-logs.html',
  styleUrl: './admin-audit-logs.css',
})
export class AdminAuditLogs implements OnInit {
  public readonly availableMethods: HttpMethod[] = ['POST', 'PUT', 'PATCH', 'DELETE'];
  public readonly pageSizeOptions: number[] = [25, 50, 100, 200];

  public entries: AuditLogEntry[] = [];
  public hasMore = false;
  public loading = true;
  public error: string | null = null;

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
    if (this.pageIndex <= 0 || this.loading) return;
    this.pageIndex--;
    this.fetch();
  }

  public nextPage(): void {
    if (!this.hasMore || this.loading) return;
    this.pageIndex++;
    this.fetch();
  }

  public statusClass(status?: number | null): string {
    if (status == null) return 'status-pill-off';
    if (status >= 500) return 'status-pill-danger';
    if (status >= 400) return 'status-pill-warning';
    return '';
  }

  private fetch(): void {
    this.loading = true;
    this.error = null;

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
      .pipe(finalize(() => this.loading = false))
      .subscribe({
        next: (page) => {
          this.entries = page.entries;
          this.hasMore = page.hasMore;
        },
        error: (err: HttpErrorResponse) => {
          const payload = err.error as { message?: string } | null;
          this.error = payload?.message ?? this.translate.instant('admin.auditLogs.loadError');
          this.entries = [];
          this.hasMore = false;
        }
      });
  }
}
