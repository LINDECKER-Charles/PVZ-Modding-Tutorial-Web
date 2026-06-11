import { ChangeDetectionStrategy, Component, computed, input, output } from '@angular/core';
import { CommonModule } from '@angular/common';
import { TranslateModule } from '@ngx-translate/core';

import { UserModel } from '../../../../../models/user/user.model';
import { Role, Roles, rank } from '../../../../../models/user/roles';
import { PvzfSpriteComponent } from '../../../../shared/pvzf-sprite/pvzf-sprite';

/**
 * Panneau « Actions de modération » : ban/unban, gel/dégel, promotions et
 * suppression de compte. Présentation pure : les autorisations dérivent des
 * inputs (`canModerate`, `actorRole`), chaque action remonte en `output()`
 * et le parent garde les confirmations + appels service.
 */
@Component({
  selector: 'app-admin-user-moderation-panel',
  standalone: true,
  imports: [CommonModule, TranslateModule, PvzfSpriteComponent],
  templateUrl: './admin-user-moderation-panel.html',
  styleUrl: './admin-user-moderation-panel.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AdminUserModerationPanel {
  public readonly user = input.required<UserModel>();
  /** Rôle de l'admin courant (pour le surclassement strict des promotions). */
  public readonly actorRole = input<Role | string | undefined>(undefined);
  /** True quand l'acteur surclasse la cible (calculé par le parent). */
  public readonly canModerate = input(false);
  /** Action de gel/dégel en vol. */
  public readonly freezing = input(false);

  /** Bannir (`true`) / lever le ban (`false`). */
  public readonly ban = output<boolean>();
  public readonly roleChange = output<Role>();
  public readonly deleteAccount = output<void>();
  public readonly freezeRequest = output<void>();
  public readonly unfreezeRequest = output<void>();

  public readonly isTargetAdmin = computed(() => this.user().role === Roles.Admin);
  public readonly isTargetUser = computed(() => this.user().role === Roles.User);
  public readonly isTargetModder = computed(() => this.user().role === Roles.Moddeur);
  public readonly isTargetModerator = computed(() => this.user().role === Roles.Moderateur);
  /** Cible gelée (rôle BANNED). */
  public readonly isTargetFrozen = computed(() => this.user().role === Roles.Banned);

  /**
   * Mirrors the back-end PatchUserRole guards: the actor must strictly outrank
   * both the target's current role (canModerate) and the role being granted.
   */
  public canGrantRole(role: Role): boolean {
    return this.canModerate() && rank(this.actorRole()) > rank(role);
  }
}
