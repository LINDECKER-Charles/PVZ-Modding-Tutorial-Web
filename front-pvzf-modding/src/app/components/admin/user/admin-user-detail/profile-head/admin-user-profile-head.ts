import { ChangeDetectionStrategy, Component, computed, input, output } from '@angular/core';
import { CommonModule } from '@angular/common';
import { TranslateModule } from '@ngx-translate/core';

import { UserModel } from '../../../../../models/user/user.model';
import {
  AdminUserDetailTab,
  extraField,
  rolePillClass,
  statusPillClass,
  userInitial,
} from '../admin-user-detail.utils';

/**
 * En-tête de la fiche utilisateur admin : avatar, identité, méta (compteurs)
 * et barre d'onglets. Présentation pure : les données arrivent en `input()`,
 * la sélection d'onglet remonte via `tabSelect` (chargement paresseux côté parent).
 */
@Component({
  selector: 'app-admin-user-profile-head',
  standalone: true,
  imports: [CommonModule, TranslateModule],
  templateUrl: './admin-user-profile-head.html',
  styleUrl: './admin-user-profile-head.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AdminUserProfileHead {
  public readonly user = input.required<UserModel>();
  public readonly userImage = input<string | null>(null);
  public readonly activeTab = input.required<AdminUserDetailTab>();

  public readonly contentLoaded = input(false);
  public readonly contentTotal = input(0);
  public readonly conversationsLoaded = input(false);
  public readonly conversationsTotal = input(0);
  public readonly mediaLoaded = input(false);
  public readonly mediaTotal = input(0);
  public readonly activityCount = input(0);

  public readonly tabSelect = output<AdminUserDetailTab>();

  /** Date d'inscription (champ d'affichage hors `UserModel`). */
  public readonly createdAt = computed(() => extraField(this.user(), 'createdAt'));

  public rolePillClass(role: string): string {
    return rolePillClass(role);
  }

  public statusPillClass(role: string): string {
    return statusPillClass(role);
  }

  public initial(u: UserModel): string {
    return userInitial(u);
  }

  public selectTab(tab: AdminUserDetailTab): void {
    this.tabSelect.emit(tab);
  }
}
