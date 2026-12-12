import {ChangeDetectionStrategy, Component, DestroyRef, OnInit, computed, inject, signal, PLATFORM_ID} from '@angular/core';
import {takeUntilDestroyed} from '@angular/core/rxjs-interop';
import { CommonModule, isPlatformBrowser } from '@angular/common';
import {RouterModule} from '@angular/router';
import {FormsModule} from '@angular/forms';
import {Subject} from 'rxjs';
import {debounceTime, distinctUntilChanged} from 'rxjs/operators';
import {finalize} from 'rxjs/operators';
import {TranslateModule, TranslateService} from '@ngx-translate/core';

import {UserModel} from '../../../../models/user/user.model';
import {AdminRequest} from '../../../../services/request/admin/admin-request';
import {RevealDirective} from '../../../../directives/reveal.directive';
import {LocLinkPipe} from '../../../../pipes/loc-link.pipe';
import {EmptyStateComponent} from '../../../shared/empty-state/empty-state';
import {PaginationComponent} from '../../../shared/pagination/pagination';
import {SelectComponent} from '../../../shared/select/select.component';
import {SelectOption} from '../../../shared/select/select.model';
import {literalOptions} from '../../../shared/select/select-options';

type RoleFilter = 'ALL' | 'USER' | 'ADMIN' | 'SUPER_ADMIN' | 'BANNED';
type VerificationFilter = 'ALL' | 'VERIFIED' | 'UNVERIFIED';

/**
 * Champs d'affichage seule renvoyés par l'endpoint liste (`UsersInfo`) mais non
 * déclarés sur `UserModel` (lecture seule, modèles hors périmètre). Lus de façon
 * défensive pour rester type-safe sans toucher au modèle partagé.
 */
type UserRow = UserModel & {
  createdAt?: string | null;
  topicsCount?: number | null;
  commentsCount?: number | null;
};

@Component({
  selector: 'app-admin-users',
  standalone: true,
  imports: [
    CommonModule,
    RouterModule,
    FormsModule,
    TranslateModule,
    RevealDirective,
    LocLinkPipe,
    EmptyStateComponent,
    PaginationComponent,
    SelectComponent,
  ],
  templateUrl: './admin-users.html',
  styleUrl: './admin-users.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AdminUsers implements OnInit {
  public readonly users = signal<UserRow[]>([]);

  public readonly pageSizeOptions = [20, 50, 100] as const;
  public readonly pageSizeSelectOptions = literalOptions(this.pageSizeOptions);
  public readonly pageSize = signal<number>(20);

  public readonly roleOptions: readonly SelectOption<RoleFilter>[] = [
    { value: 'ALL', labelKey: 'admin.users.allRoles' },
    { value: 'USER', labelKey: 'common.role.USER' },
    { value: 'ADMIN', labelKey: 'common.role.ADMIN' },
    { value: 'SUPER_ADMIN', labelKey: 'common.role.SUPER_ADMIN' },
    { value: 'BANNED', labelKey: 'admin.users.banned' },
  ];
  public readonly verificationOptions: readonly SelectOption<VerificationFilter>[] = [
    { value: 'ALL', labelKey: 'admin.users.allStatuses' },
    { value: 'VERIFIED', labelKey: 'admin.users.verified' },
    { value: 'UNVERIFIED', labelKey: 'admin.users.unverified' },
  ];
  public readonly page = signal(1);
  public readonly total = signal(0);

  public readonly loading = signal(true);
  public readonly error = signal<string | null>(null);

  // Champs liés en deux-sens via ngModel (mise à jour synchrone côté input).
  public search = '';
  public roleFilter: RoleFilter = 'ALL';
  public verificationFilter: VerificationFilter = 'ALL';

  private readonly platformId = inject(PLATFORM_ID);
  private readonly adminRequest = inject(AdminRequest);
  private readonly translate = inject(TranslateService);
  private readonly destroyRef = inject(DestroyRef);

  private readonly searchInput$ = new Subject<string>();

  public readonly totalPages = computed(() =>
    Math.max(1, Math.ceil(this.total() / this.pageSize()))
  );

  public ngOnInit(): void {
    if (!isPlatformBrowser(this.platformId)) return;

    this.searchInput$
      .pipe(debounceTime(300), distinctUntilChanged(), takeUntilDestroyed(this.destroyRef))
      .subscribe(() => this.reload(1));

    this.reload(1);
  }

  public onSearchChange(): void {
    this.searchInput$.next(this.search);
  }

  public onFilterChange(): void {
    this.reload(1);
  }

  public onPageSizeChange(size: number): void {
    this.pageSize.set(size);
    this.reload(1);
  }

  public goToPage(target: number): void {
    const bounded = Math.min(Math.max(1, target), this.totalPages());
    if (bounded === this.page()) return;
    this.reload(bounded);
  }

  // ===== Mapping charte (pills) =====

  /** Classe de pill de rôle de la charte admin (`.role-*`). */
  public rolePillClass(role: string): string {
    switch (role) {
      case 'ADMIN':
      case 'SUPER_ADMIN':
        return 'role-admin';
      case 'MODDEUR':
      case 'MODERATEUR':
        return 'role-moddeur';
      default:
        return 'role-user';
    }
  }

  /** Classe de pill de statut (actif / gelé / banni). */
  public statusPillClass(role: string): string {
    if (role === 'BANNED') return 'st-banned';
    return 'st-active';
  }

  /** Libellé i18n du statut dérivé du rôle. */
  public statusLabelKey(role: string): string {
    return role === 'BANNED' ? 'admin.userDetail.banned' : 'admin.userDetail.active';
  }

  /** Initiale d'avatar (fallback monogramme). */
  public initial(u: UserModel): string {
    return (u.username || u.email || '?').charAt(0).toUpperCase();
  }

  private reload(page: number): void {
    this.loading.set(true);
    this.error.set(null);
    this.page.set(page);

    const filters = {
      search: this.search,
      role: this.roleFilter === 'ALL' ? undefined : this.roleFilter,
      verified: this.verificationFilter === 'ALL'
        ? undefined
        : this.verificationFilter === 'VERIFIED',
    };

    this.adminRequest
      .getUsers(this.pageSize(), (page - 1) * this.pageSize(), filters)
      .pipe(finalize(() => this.loading.set(false)), takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (res) => {
          this.users.set(res.items as UserRow[]);
          this.total.set(res.total);

          // Si la page demandée est vide (ex. suppression), on recule d'une
          // page pour éviter une vue vide alors que des résultats existent.
          if (res.items.length === 0 && this.page() > 1 && this.total() > 0) {
            this.reload(this.totalPages());
          }
        },
        error: () => {
          this.error.set(this.translate.instant('admin.users.loadError'));
        },
      });
  }
}
