import { CommonModule } from '@angular/common';
import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  HostListener,
  computed,
  inject,
  signal,
} from '@angular/core';
import { NavigationEnd, Router } from '@angular/router';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { filter } from 'rxjs';
import { RouterLink } from '@angular/router';
import { TranslateModule } from '@ngx-translate/core';

import { NotificationStoreService } from '../../../services/user/notification-store.service';
import { LanguageService } from '../../../services/core/language';
import { NotificationDto } from '../../../models/user/notification.model';
import { localizeCommands } from '../../../pipes/loc-link.pipe';
import { LocLinkPipe } from '../../../pipes/loc-link.pipe';
import { NotificationTextPipe } from '../../../pipes/notification-text.pipe';

/**
 * Cloche du header : badge de non-lus + dropdown des dernières notifications.
 * Signal-first / OnPush ; fermeture au clic extérieur et à `Escape`.
 */
@Component({
  selector: 'app-notification-bell',
  standalone: true,
  imports: [CommonModule, RouterLink, TranslateModule, LocLinkPipe, NotificationTextPipe],
  templateUrl: './notification-bell.component.html',
  styleUrl: './notification-bell.component.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class NotificationBellComponent {

  private readonly store = inject(NotificationStoreService);
  private readonly language = inject(LanguageService);
  private readonly router = inject(Router);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);

  public readonly preview = this.store.preview;
  public readonly unreadCount = this.store.unreadCount;
  public readonly hasUnread = computed(() => this.store.unreadCount() > 0);
  /** Badge borné pour l'affichage (au-delà de 99 : « 99+ »). */
  public readonly badge = computed(() => {
    const count = this.store.unreadCount();
    return count > 99 ? '99+' : String(count);
  });

  private readonly openState = signal(false);
  public readonly open = this.openState.asReadonly();

  constructor() {
    this.router.events
      .pipe(
        filter((event) => event instanceof NavigationEnd),
        takeUntilDestroyed(),
      )
      .subscribe(() => this.close());
  }

  public toggle(): void {
    this.openState.update((v) => !v);
  }

  public close(): void {
    this.openState.set(false);
  }

  /** Clic sur un item : marque lu puis navigue vers la cible (localisée si interne). */
  public async openNotification(notif: NotificationDto): Promise<void> {
    this.close();
    void this.store.markRead(notif.id);

    if (notif.link) {
      const commands = localizeCommands(notif.link, this.language.current());
      if (typeof commands === 'string') {
        void this.router.navigateByUrl(commands);
      } else {
        void this.router.navigate(commands);
      }
    }
  }

  public markAllRead(): void {
    void this.store.markAllRead();
  }

  public trackById(_index: number, notif: NotificationDto): number {
    return notif.id;
  }

  @HostListener('document:click', ['$event'])
  public onDocumentClick(event: MouseEvent): void {
    if (!this.openState()) return;
    if (!this.host.nativeElement.contains(event.target as Node)) {
      this.close();
    }
  }

  @HostListener('document:keydown.escape')
  public onEscape(): void {
    if (this.openState()) this.close();
  }
}
