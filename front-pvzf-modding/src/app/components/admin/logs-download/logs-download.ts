import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  inject,
  PLATFORM_ID,
  signal,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { CommonModule, isPlatformBrowser } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { HttpErrorResponse } from '@angular/common/http';
import { TranslateModule, TranslateService } from '@ngx-translate/core';
import { finalize } from 'rxjs/operators';
import { AdminRequest } from '../../../services/request/admin/admin-request';
import { RevealDirective } from '../../../directives/reveal.directive';

@Component({
  selector: 'app-admin-logs-download',
  standalone: true,
  imports: [CommonModule, FormsModule, TranslateModule, RevealDirective],
  templateUrl: './logs-download.html',
  styleUrl: './logs-download.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AdminLogsDownload {
  public fromFilter = '';
  public toFilter = '';

  public readonly downloading = signal(false);
  public readonly error = signal<string | null>(null);

  private readonly platformId = inject(PLATFORM_ID);
  private readonly adminRequest = inject(AdminRequest);
  private readonly translate = inject(TranslateService);
  private readonly destroyRef = inject(DestroyRef);

  public download(): void {
    if (!isPlatformBrowser(this.platformId) || this.downloading()) return;

    this.error.set(null);

    if (this.fromFilter && this.toFilter && this.fromFilter > this.toFilter) {
      this.error.set(this.translate.instant('admin.logsDownload.invalidRange'));
      return;
    }

    this.downloading.set(true);

    this.adminRequest
      .downloadLogs(this.fromFilter || undefined, this.toFilter || undefined)
      .pipe(
        finalize(() => this.downloading.set(false)),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe({
        error: (err: HttpErrorResponse) => {
          const payload = err.error as { message?: string } | null;
          this.error.set(payload?.message ?? this.translate.instant('admin.logsDownload.error'));
        },
      });
  }

  public reset(): void {
    this.fromFilter = '';
    this.toFilter = '';
    this.error.set(null);
  }
}
