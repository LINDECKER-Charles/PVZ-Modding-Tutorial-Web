import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { CommonModule } from '@angular/common';
import { RouterModule } from '@angular/router';
import { TranslateModule } from '@ngx-translate/core';

import { AuditLogEntry } from '../../../../../models/audit/audit-log.model';
import { LocLinkPipe } from '../../../../../pipes/loc-link.pipe';
import { EmptyStateComponent } from '../../../../shared/empty-state/empty-state';
import { PvzfSpriteComponent } from '../../../../shared/pvzf-sprite/pvzf-sprite';

/**
 * Onglet « Activité » : journal d'audit récent de l'utilisateur (table en
 * lecture seule + lien vers le journal complet filtré). Présentation pure,
 * le parent charge les entrées au démarrage.
 */
@Component({
  selector: 'app-admin-user-activity-panel',
  standalone: true,
  imports: [CommonModule, RouterModule, TranslateModule, LocLinkPipe, EmptyStateComponent, PvzfSpriteComponent],
  templateUrl: './admin-user-activity-panel.html',
  styleUrl: './admin-user-activity-panel.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AdminUserActivityPanel {
  public readonly entries = input.required<AuditLogEntry[]>();
  public readonly loading = input(false);
  public readonly error = input<string | null>(null);
  /** Id de l'utilisateur inspecté (lien « tout voir » filtré), null si inconnu. */
  public readonly userId = input<number | null>(null);

  /** Méthode HTTP normalisée pour la classe de pill `.m-*` (GET par défaut). */
  public methodClass(method?: string | null): string {
    const m = (method || 'GET').toUpperCase();
    return `m-${m}`;
  }

  public statusClass(status?: number | null): string {
    if (status == null) return 'status-pill-off';
    if (status >= 500) return 'status-pill-danger';
    if (status >= 400) return 'status-pill-warning';
    return '';
  }
}
