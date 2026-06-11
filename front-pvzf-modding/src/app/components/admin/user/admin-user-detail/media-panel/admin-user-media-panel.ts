import { ChangeDetectionStrategy, Component, computed, inject, input, output, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { RouterModule } from '@angular/router';
import { TranslateModule } from '@ngx-translate/core';

import { AdminUserMediaItem } from '../../../../../models/admin/admin-moderation.model';
import { LanguageService } from '../../../../../services/core/language';
import { EmptyStateComponent } from '../../../../shared/empty-state/empty-state';
import { PaginationComponent } from '../../../../shared/pagination/pagination';
import { PvzfSpriteComponent } from '../../../../shared/pvzf-sprite/pvzf-sprite';
import { MediaThumbState, pageCount, pageRangeFrom, pageRangeTo } from '../admin-user-detail.utils';

/**
 * Onglet « Médias » (lecture seule) : galerie des images uploadées par
 * l'utilisateur avec lien vers la ressource d'origine. Présentation pure :
 * la pagination remonte en `output()`, le parent garde le chargement — y
 * compris celui des vignettes (`thumbs`, blob authentifié → objectURL, la
 * diffusion statique des uploads n'étant pas garantie en production). Clic
 * sur une vignette prête = lightbox plein format réutilisant le même blob.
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
  /** Vignettes chargées par le parent (blob authentifié), indexées par chemin de stockage. */
  public readonly thumbs = input<Record<string, MediaThumbState>>({});

  public readonly pageChange = output<number>();

  private readonly language = inject(LanguageService);

  public readonly totalPages = computed(() => pageCount(this.total(), this.pageSize()));
  public readonly rangeFrom = computed(() => pageRangeFrom(this.page(), this.pageSize(), this.total()));
  public readonly rangeTo = computed(() => pageRangeTo(this.page(), this.pageSize(), this.total()));

  /** Image affichée en plein format dans la lightbox (chemin de stockage), null = fermée. */
  public readonly lightboxPath = signal<string | null>(null);
  public readonly lightboxOpen = computed(() => this.lightboxPath() !== null);
  public readonly lightboxUrl = computed<string | null>(() => {
    const path = this.lightboxPath();
    return path ? (this.thumbs()[path]?.url ?? null) : null;
  });

  /** État de la vignette d'un média (par défaut : en chargement). */
  public thumb(item: AdminUserMediaItem): MediaThumbState {
    return this.thumbs()[item.path] ?? { status: 'loading' };
  }

  /** Ouvre l'aperçu plein format ; no-op tant que la vignette n'est pas prête. */
  public openLightbox(item: AdminUserMediaItem): void {
    if (this.thumb(item).status !== 'ok') return;
    this.lightboxPath.set(item.path);
  }

  public closeLightbox(): void {
    this.lightboxPath.set(null);
  }

  /** Lien de consultation de la ressource d'origine d'un média, ou null si non navigable. */
  public mediaLinkFor(item: AdminUserMediaItem): unknown[] | null {
    if (!item.resourceLink) return null;
    const lang = this.language.current();
    if (item.source === 'forum') return ['/', lang, 'forum', item.resourceLink];
    if (item.source === 'tutorial') return ['/', lang, 'tutorial', 'lecon', item.resourceLink];
    return null;
  }
}
