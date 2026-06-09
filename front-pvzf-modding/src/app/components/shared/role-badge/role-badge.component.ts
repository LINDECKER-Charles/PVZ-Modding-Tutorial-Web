import {
  ChangeDetectionStrategy,
  Component,
  Input,
  computed,
  signal,
} from '@angular/core';
import { TranslateModule } from '@ngx-translate/core';

import { Roles } from '../../../models/user/roles';

/** Familles visuelles exposées au template (classe CSS + clé i18n). */
type RoleTier = 'moddeur' | 'moderator' | 'admin' | 'super-admin';

/**
 * Pastille de rôle réutilisable (leçon, forum, curriculum).
 * N'affiche rien pour USER/BANNED : seuls les rôles à privilèges portent un chip.
 * Le libellé reste textuel (pas couleur/icône seule) pour l'accessibilité.
 */
@Component({
  selector: 'app-role-badge',
  standalone: true,
  imports: [TranslateModule],
  templateUrl: './role-badge.component.html',
  styleUrl: './role-badge.component.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class RoleBadgeComponent {

  private readonly _role = signal<string | null | undefined>(null);

  @Input({ required: true })
  set role(value: string | null | undefined) {
    this._role.set(value);
  }

  protected readonly tier = computed<RoleTier | null>(() => {
    switch (this._role()) {
      case Roles.SuperAdmin:
        return 'super-admin';
      case Roles.Admin:
        return 'admin';
      case Roles.Moderateur:
        return 'moderator';
      case Roles.Moddeur:
        return 'moddeur';
      default:
        return null;
    }
  });

  protected readonly labelKey = computed<string>(() => `common.role.${this._role()}`);
}
