import {ChangeDetectionStrategy, Component, DestroyRef, OnInit, computed, inject, signal, PLATFORM_ID} from '@angular/core';
import {takeUntilDestroyed} from '@angular/core/rxjs-interop';
import { CommonModule, isPlatformBrowser } from '@angular/common';
import {RouterModule} from '@angular/router';
import {finalize} from 'rxjs/operators';
import {TranslateModule, TranslateService} from '@ngx-translate/core';

import {AdminRequest} from '../../../services/request/admin/admin-request';
import {AdminModerationQueue} from '../../../models/admin/admin-moderation.model';
import {RevealDirective} from '../../../directives/reveal.directive';
import { LocLinkPipe } from '../../../pipes/loc-link.pipe';

@Component({
  selector: 'app-admin-moderation',
  standalone: true,
  imports: [CommonModule, RouterModule, TranslateModule, RevealDirective,  LocLinkPipe],
  templateUrl: './admin-moderation.html',
  styleUrl: './admin-moderation.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AdminModeration implements OnInit {
  public readonly loading = signal(true);
  public readonly error = signal<string | null>(null);
  public readonly queue = signal<AdminModerationQueue | null>(null);

  public readonly needsReviewCount = computed(() => this.bucketSize(this.queue()?.needsReview));
  public readonly teamDraftsCount = computed(() => this.bucketSize(this.queue()?.teamDrafts));
  public readonly isEmpty = computed(() =>
    !this.loading() && this.needsReviewCount() === 0 && this.teamDraftsCount() === 0
  );

  private readonly platformId = inject(PLATFORM_ID);
  private readonly adminRequest = inject(AdminRequest);
  private readonly translate = inject(TranslateService);
  private readonly destroyRef = inject(DestroyRef);

  public ngOnInit(): void {
    if (!isPlatformBrowser(this.platformId)) return;
    this.reload();
  }

  public reload(): void {
    this.loading.set(true);
    this.error.set(null);

    this.adminRequest.getModerationQueue()
      .pipe(finalize(() => this.loading.set(false)), takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (queue) => this.queue.set(queue),
        error: () => this.error.set(this.translate.instant('admin.moderation.loadError')),
      });
  }

  private bucketSize(bucket?: AdminModerationQueue['needsReview']): number {
    if (!bucket) return 0;
    return bucket.lessons.length + bucket.topics.length;
  }
}
