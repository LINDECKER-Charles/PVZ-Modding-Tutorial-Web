import {
  ChangeDetectionStrategy,
  ChangeDetectorRef,
  Component,
  OnInit,
  computed,
  inject,
  signal,
} from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { Router } from '@angular/router';
import { TranslateModule, TranslateService } from '@ngx-translate/core';
import { CommonModule } from '@angular/common';

import { NotificationService } from '../../../services/request/user/notification.service';
import { NotificationStoreService } from '../../../services/user/notification-store.service';
import { LanguageService } from '../../../services/core/language';
import { ToastService } from '../../../services/toaster/toast.service';
import { NotificationDto } from '../../../models/user/notification.model';
import { localizeCommands } from '../../../pipes/loc-link.pipe';
import { NotificationTextPipe } from '../../../pipes/notification-text.pipe';

/**
 * Centre de notifications complet : liste paginée, marquage lu au clic,
 * « tout marquer lu ». Signal-first / OnPush. Synchronise le store partagé
 * (cloche du header) sur les mutations pour garder le compteur exact.
 */
@Component({
  selector: 'app-notifications-list',
  standalone: true,
  imports: [CommonModule, TranslateModule, NotificationTextPipe],
  templateUrl: './notifications-list.html',
  styleUrl: './notifications-list.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class NotificationsListComponent implements OnInit {

  private readonly service = inject(NotificationService);
  private readonly store = inject(NotificationStoreService);
  private readonly language = inject(LanguageService);
  private readonly toaster = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly router = inject(Router);
  private readonly cdr = inject(ChangeDetectorRef);

  public readonly items = signal<NotificationDto[]>([]);
  public readonly total = signal<number>(0);
  public readonly loading = signal<boolean>(false);
  public readonly hasError = signal<boolean>(false);

  public readonly limit = signal<number>(20);
  public readonly offset = signal<number>(0);

  public readonly hasUnread = this.store.unreadCount;

  public readonly currentPage = computed(() =>
    Math.floor(this.offset() / this.limit()) + 1
  );

  public readonly pageCount = computed(() => {
    const limit = this.limit();
    return limit > 0 ? Math.max(1, Math.ceil(this.total() / limit)) : 1;
  });

  public readonly canPrev = computed(() => this.offset() > 0);
  public readonly canNext = computed(() => this.offset() + this.limit() < this.total());

  async ngOnInit(): Promise<void> {
    await this.load();
  }

  public async load(): Promise<void> {
    this.loading.set(true);
    this.hasError.set(false);
    try {
      const page = await firstValueFrom(this.service.list(this.limit(), this.offset()));
      this.items.set(page.items);
      this.total.set(page.total);
    } catch (error) {
      console.error(error);
      this.hasError.set(true);
      this.toaster.error(this.errorMessage(error));
    } finally {
      this.loading.set(false);
      this.cdr.markForCheck();
    }
  }

  /** Clic sur une notification : marque lu (local + store + backend) puis navigue. */
  public async open(notif: NotificationDto): Promise<void> {
    if (!notif.isRead) {
      this.items.update((list) =>
        list.map((n) => (n.id === notif.id ? { ...n, isRead: true } : n))
      );
      void this.store.markRead(notif.id);
    }

    if (notif.link) {
      const commands = localizeCommands(notif.link, this.language.current());
      if (typeof commands === 'string') {
        void this.router.navigateByUrl(commands);
      } else {
        void this.router.navigate(commands);
      }
    }
  }

  public async markAllRead(): Promise<void> {
    this.items.update((list) => list.map((n) => ({ ...n, isRead: true })));
    await this.store.markAllRead();
  }

  /** Supprime toutes les notifications après confirmation, puis vide la vue paginée + le store. */
  public async clearAll(): Promise<void> {
    if (this.items().length === 0) return;
    if (!confirm(this.translate.instant('notifications.clearAllConfirm'))) return;

    this.items.set([]);
    this.total.set(0);
    this.offset.set(0);
    await this.store.clearAll();
  }

  public async prevPage(): Promise<void> {
    if (!this.canPrev()) return;
    this.offset.set(Math.max(0, this.offset() - this.limit()));
    await this.load();
  }

  public async nextPage(): Promise<void> {
    if (!this.canNext()) return;
    this.offset.set(this.offset() + this.limit());
    await this.load();
  }

  public trackById(_index: number, notif: NotificationDto): number {
    return notif.id;
  }

  private errorMessage(error: unknown): string {
    const err = error as { error?: { message?: string } };
    return err?.error?.message ?? 'Unable to load notifications.';
  }
}
