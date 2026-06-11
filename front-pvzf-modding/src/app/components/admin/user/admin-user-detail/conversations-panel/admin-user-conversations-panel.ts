import { ChangeDetectionStrategy, Component, computed, input, output } from '@angular/core';
import { CommonModule } from '@angular/common';
import { TranslateModule } from '@ngx-translate/core';

import {
  AdminConversationMessageItem,
  AdminUserConversationItem,
} from '../../../../../models/admin/admin-moderation.model';
import { EmptyStateComponent } from '../../../../shared/empty-state/empty-state';
import { PaginationComponent } from '../../../../shared/pagination/pagination';
import { PvzfSpriteComponent } from '../../../../shared/pvzf-sprite/pvzf-sprite';
import { MediaThumbState, pageCount, pageRangeFrom, pageRangeTo } from '../admin-user-detail.utils';

/**
 * Onglet « Conversations » (lecture seule) : liste des conversations privées
 * de l'utilisateur et panneau détail (messages envoyés ET reçus).
 * Présentation pure : ouverture/fermeture du détail et pagination remontent
 * en `output()`, le parent garde l'état sélectionné et les appels service.
 */
@Component({
  selector: 'app-admin-user-conversations-panel',
  standalone: true,
  imports: [CommonModule, TranslateModule, EmptyStateComponent, PaginationComponent, PvzfSpriteComponent],
  templateUrl: './admin-user-conversations-panel.html',
  styleUrl: './admin-user-conversations-panel.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AdminUserConversationsPanel {
  /** Id de l'utilisateur inspecté (oriente les bulles envoyées/reçues). */
  public readonly userId = input<number | null>(null);

  public readonly conversations = input.required<AdminUserConversationItem[]>();
  public readonly total = input(0);
  public readonly page = input(1);
  public readonly pageSize = input(20);
  public readonly loading = input(false);
  public readonly error = input<string | null>(null);

  /** Conversation ouverte dans le panneau détail (null = liste). */
  public readonly selected = input<AdminUserConversationItem | null>(null);
  public readonly messages = input<AdminConversationMessageItem[]>([]);
  public readonly messagesTotal = input(0);
  public readonly messagesPage = input(1);
  public readonly messagesPageSize = input(30);
  public readonly messagesLoading = input(false);
  public readonly messagesError = input<string | null>(null);
  /**
   * Images du fil chargées par le parent (blob authentifié → objectURL), indexées par
   * `imagePath` : l'endpoint média gaté (`imageUrl`) est réservé aux membres de la
   * conversation, donc inaccessible à la vue modération.
   */
  public readonly thumbs = input<Record<string, MediaThumbState>>({});

  public readonly conversationOpen = output<AdminUserConversationItem>();
  public readonly conversationClose = output<void>();
  public readonly pageChange = output<number>();
  public readonly messagesPageChange = output<number>();

  public readonly totalPages = computed(() => pageCount(this.total(), this.pageSize()));
  public readonly rangeFrom = computed(() => pageRangeFrom(this.page(), this.pageSize(), this.total()));
  public readonly rangeTo = computed(() => pageRangeTo(this.page(), this.pageSize(), this.total()));
  public readonly messagesTotalPages = computed(() => pageCount(this.messagesTotal(), this.messagesPageSize()));

  /** True si le message a été envoyé par l'utilisateur inspecté (bulle à droite). */
  public isOwnMessage(msg: AdminConversationMessageItem): boolean {
    return msg.senderId === this.userId();
  }

  /** État de l'image d'un message (par défaut : en chargement), null si non affichable. */
  public imageThumb(msg: AdminConversationMessageItem): MediaThumbState | null {
    if (msg.type !== 'image' || !msg.imagePath) return null;
    return this.thumbs()[msg.imagePath] ?? { status: 'loading' };
  }
}
