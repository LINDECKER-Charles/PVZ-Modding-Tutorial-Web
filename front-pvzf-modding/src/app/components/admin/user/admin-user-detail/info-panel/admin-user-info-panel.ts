import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { CommonModule } from '@angular/common';
import { TranslateModule } from '@ngx-translate/core';

import { UserModel } from '../../../../../models/user/user.model';
import { extraField, rolePillClass } from '../admin-user-detail.utils';
import { PvzfSpriteComponent } from '../../../../shared/pvzf-sprite/pvzf-sprite';

/**
 * Bloc « Informations » de la fiche utilisateur admin : identité, rôle,
 * statut, vérification et champs d'affichage seul (langue, dates).
 * Présentation pure, lecture défensive via `extraField`.
 */
@Component({
  selector: 'app-admin-user-info-panel',
  standalone: true,
  imports: [CommonModule, TranslateModule, PvzfSpriteComponent],
  templateUrl: './admin-user-info-panel.html',
  styleUrl: './admin-user-info-panel.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AdminUserInfoPanel {
  public readonly user = input.required<UserModel>();

  public rolePillClass(role: string): string {
    return rolePillClass(role);
  }

  public extra(key: 'language' | 'createdAt' | 'lastActivity'): string | null {
    return extraField(this.user(), key);
  }
}
