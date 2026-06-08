import { CommonModule } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { RouterLink } from '@angular/router';
import { TranslateModule } from '@ngx-translate/core';

import { MessagingStoreService } from '../../../services/user/messaging-store.service';
import { LocLinkPipe } from '../../../pipes/loc-link.pipe';

/**
 * Icône de messagerie du header : badge de messages non lus + lien vers `/messages`.
 * Signal-first / OnPush. Le compteur provient du store partagé (alimenté SignalR).
 */
@Component({
  selector: 'app-messaging-bell',
  standalone: true,
  imports: [CommonModule, RouterLink, TranslateModule, LocLinkPipe],
  templateUrl: './messaging-bell.component.html',
  styleUrl: './messaging-bell.component.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class MessagingBellComponent {

  private readonly store = inject(MessagingStoreService);

  public readonly unreadTotal = this.store.unreadTotal;
  public readonly hasUnread = computed(() => this.store.unreadTotal() > 0);
  public readonly badge = computed(() => {
    const count = this.store.unreadTotal();
    return count > 99 ? '99+' : String(count);
  });
}
