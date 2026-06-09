import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  inject,
  OnInit,
  PLATFORM_ID,
  signal,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { CommonModule, isPlatformBrowser } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { TranslateModule, TranslateService } from '@ngx-translate/core';
import { finalize } from 'rxjs/operators';
import { AdminRequest } from '../../../services/request/admin/admin-request';
import { StorageStats } from '../../../models/admin/storage-stats.model';
import { RevealDirective } from '../../../directives/reveal.directive';

@Component({
  selector: 'app-admin-storage-stats',
  standalone: true,
  imports: [CommonModule, TranslateModule, RevealDirective],
  templateUrl: './storage-stats.html',
  styleUrl: './storage-stats.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AdminStorageStats implements OnInit {
  public readonly stats = signal<StorageStats | null>(null);
  public readonly loading = signal(true);
  public readonly recalculating = signal(false);
  public readonly error = signal<string | null>(null);

  private readonly platformId = inject(PLATFORM_ID);
  private readonly adminRequest = inject(AdminRequest);
  private readonly translate = inject(TranslateService);
  private readonly destroyRef = inject(DestroyRef);

  public ngOnInit(): void {
    if (!isPlatformBrowser(this.platformId)) return;
    this.fetch();
  }

  public recalculate(): void {
    if (this.recalculating()) return;
    this.recalculating.set(true);
    this.error.set(null);

    this.adminRequest
      .recalculateStorage()
      .pipe(
        finalize(() => this.recalculating.set(false)),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe({
        next: (stats) => this.stats.set(stats),
        error: (err: HttpErrorResponse) => this.setError(err),
      });
  }

  /** Pourcentage d'une portion sur le total (0 si total nul), pour la barre de répartition. */
  public percent(bytes: number): number {
    const total = this.stats()?.totalBytes ?? 0;
    return total > 0 ? Math.round((bytes / total) * 1000) / 10 : 0;
  }

  /** Format humain Ko/Mo/Go (base 1024), arrondi à 1 décimale. */
  public formatBytes(bytes: number): string {
    if (bytes <= 0) return '0 o';
    const units = ['o', 'Ko', 'Mo', 'Go', 'To'];
    const i = Math.min(Math.floor(Math.log(bytes) / Math.log(1024)), units.length - 1);
    const value = bytes / Math.pow(1024, i);
    return `${i === 0 ? value : value.toFixed(1)} ${units[i]}`;
  }

  private fetch(): void {
    this.loading.set(true);
    this.error.set(null);

    this.adminRequest
      .getStorageStats()
      .pipe(
        finalize(() => this.loading.set(false)),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe({
        next: (stats) => this.stats.set(stats),
        error: (err: HttpErrorResponse) => this.setError(err),
      });
  }

  private setError(err: HttpErrorResponse): void {
    const payload = err.error as { message?: string } | null;
    this.error.set(payload?.message ?? this.translate.instant('admin.storage.loadError'));
  }
}
