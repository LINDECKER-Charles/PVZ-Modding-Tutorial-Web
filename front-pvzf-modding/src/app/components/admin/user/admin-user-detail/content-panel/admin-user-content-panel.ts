import { ChangeDetectionStrategy, Component, computed, inject, input, output } from '@angular/core';
import { CommonModule } from '@angular/common';
import { RouterModule } from '@angular/router';
import { TranslateModule } from '@ngx-translate/core';

import { UserContentItem } from '../../../../../models/admin/admin-user-content.model';
import { LanguageService } from '../../../../../services/core/language';
import { EmptyStateComponent } from '../../../../shared/empty-state/empty-state';
import { PaginationComponent } from '../../../../shared/pagination/pagination';
import { contentItemKey, pageCount, pageRangeFrom, pageRangeTo } from '../admin-user-detail.utils';

/**
 * Onglet « Questions / Contenu » : table des topics et commentaires de
 * l'utilisateur avec suppression en deux temps (confirmation inline).
 * Présentation pure : pagination et suppressions remontent en `output()`,
 * le parent garde l'état (clés en attente / en vol) et les appels service.
 */
@Component({
  selector: 'app-admin-user-content-panel',
  standalone: true,
  imports: [CommonModule, RouterModule, TranslateModule, EmptyStateComponent, PaginationComponent],
  templateUrl: './admin-user-content-panel.html',
  styleUrl: './admin-user-content-panel.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AdminUserContentPanel {
  public readonly items = input.required<UserContentItem[]>();
  public readonly total = input(0);
  public readonly page = input(1);
  public readonly pageSize = input(20);
  public readonly loading = input(false);
  public readonly error = input<string | null>(null);
  public readonly canModerate = input(false);
  /** Clé `${type}:${id}` de l'item en attente de confirmation de suppression. */
  public readonly pendingDeleteKey = input<string | null>(null);
  /** Clé `${type}:${id}` de l'item en cours de suppression (requête en vol). */
  public readonly deletingKey = input<string | null>(null);

  public readonly pageChange = output<number>();
  public readonly deleteRequest = output<UserContentItem>();
  public readonly deleteConfirm = output<UserContentItem>();
  public readonly deleteCancel = output<void>();

  private readonly language = inject(LanguageService);

  public readonly totalPages = computed(() => pageCount(this.total(), this.pageSize()));
  public readonly rangeFrom = computed(() => pageRangeFrom(this.page(), this.pageSize(), this.total()));
  public readonly rangeTo = computed(() => pageRangeTo(this.page(), this.pageSize(), this.total()));

  public itemKey(item: UserContentItem): string {
    return contentItemKey(item);
  }

  public contentLinkFor(item: UserContentItem): unknown[] | null {
    const lang = this.language.current();
    if ((item.type === 'topic' || item.type === 'comment') && item.topicSlug) {
      return ['/', lang, 'forum', item.topicSlug];
    }
    return null;
  }
}
