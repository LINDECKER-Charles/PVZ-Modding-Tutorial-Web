import { ChangeDetectionStrategy, Component, computed, inject, input, output } from '@angular/core';
import { CommonModule } from '@angular/common';
import { RouterModule } from '@angular/router';
import { TranslateModule } from '@ngx-translate/core';

import { AdminUserMediaItem } from '../../../../../models/admin/admin-moderation.model';
import { LanguageService } from '../../../../../services/core/language';
import { EmptyStateComponent } from '../../../../shared/empty-state/empty-state';
import { PaginationComponent } from '../../../../shared/pagination/pagination';
import { PvzfSpriteComponent } from '../../../../shared/pvzf-sprite/pvzf-sprite';
import { pageCount, pageRangeFrom, pageRangeTo } from '../admin-user-detail.utils';

/**
 * Onglet « Médias » (lecture seule) : galerie des images uploadées par
 * l'utilisateur avec lien vers la ressource d'origine. Présentation pure :
 * la pagination remonte en `output()`, le parent garde le chargement.
 */
@Component({
  selector: 'app-admin-user-media-panel',
  standalone: true,
  imports: [CommonModule, RouterModule, TranslateModule, EmptyStateComponent, PaginationComponent, PvzfSpriteComponent],
  templateUrl: './admin-user-media-panel.html',
  styleUrl: './admin-user-media-panel.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AdminUserMediaPanel {
  public readonly items = input.required<AdminUserMediaItem[]>();
  public readonly total = input(0);
  public readonly page = input(1);
  public readonly pageSize = input(20);
  public readonly loading = input(false);
  public readonly error = input<string | null>(null);

  public readonly pageChange = output<number>();

  private readonly language = inject(LanguageService);

  public readonly totalPages = computed(() => pageCount(this.total(), this.pageSize()));
  public readonly rangeFrom = computed(() => pageRangeFrom(this.page(), this.pageSize(), this.total()));
  public readonly rangeTo = computed(() => pageRangeTo(this.page(), this.pageSize(), this.total()));

  /** Lien de consultation de la ressource d'origine d'un média, ou null si non navigable. */
  public mediaLinkFor(item: AdminUserMediaItem): unknown[] | null {
    if (!item.resourceLink) return null;
    const lang = this.language.current();
    if (item.source === 'forum') return ['/', lang, 'forum', item.resourceLink];
    if (item.source === 'tutorial') return ['/', lang, 'tutorial', 'lecon', item.resourceLink];
    return null;
  }
}
