import {ChangeDetectionStrategy, Component, DestroyRef, OnInit, PLATFORM_ID, computed, inject, signal} from '@angular/core';
import {takeUntilDestroyed} from '@angular/core/rxjs-interop';
import {CommonModule, isPlatformBrowser} from '@angular/common';
import {ActivatedRoute, Router, RouterModule} from '@angular/router';
import {HttpErrorResponse} from '@angular/common/http';
import {catchError, of} from 'rxjs';
import {finalize} from 'rxjs/operators';
import {TranslateModule, TranslateService} from '@ngx-translate/core';
import {AdminRequest} from '../../../../services/request/admin/admin-request';
import {ModerationService} from '../../../../services/request/moderation/moderation.service';
import {AuthService} from '../../../../services/request/auth.service';
import {UserModel} from '../../../../models/user/user.model';
import {AuditLogEntry} from '../../../../models/audit/audit-log.model';
import {Role, Roles, canActOn, rank} from '../../../../models/user/roles';
import {RevealDirective} from '../../../../directives/reveal.directive';
import {UserContentItem} from '../../../../models/admin/admin-user-content.model';
import {LanguageService} from '../../../../services/core/language';
import { LocLinkPipe } from '../../../../pipes/loc-link.pipe';
import { ModerationModalComponent } from '../../../shared/moderation-modal/moderation-modal';

@Component({
  selector: 'app-admin-user-detail',
  standalone: true,
  imports: [CommonModule, RouterModule, TranslateModule, RevealDirective, ModerationModalComponent,  LocLinkPipe],
  templateUrl: './admin-user-detail.html',
  styleUrl: './admin-user-detail.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AdminUserDetail implements OnInit {
  public readonly loading = signal(true);
  public readonly error = signal('');

  public readonly user = signal<UserModel | null>(null);
  public readonly userImage = signal<string | null>(null);

  public readonly recentActions = signal<AuditLogEntry[]>([]);
  public readonly logsLoading = signal(false);
  public readonly logsError = signal<string | null>(null);

  private readonly recentActionsLimit = 20;

  // ===== Onglet "Messages" (contenu utilisateur) =====
  public readonly activeTab = signal<'details' | 'content'>('details');

  public readonly content = signal<UserContentItem[]>([]);
  public readonly contentTotal = signal(0);
  public readonly contentPage = signal(1);
  public readonly contentPageSize = 20;
  public readonly contentLoading = signal(false);
  public readonly contentError = signal<string | null>(null);
  public readonly contentLoaded = signal(false);

  /** Clé `${type}:${id}` de l'item en attente de confirmation de suppression. */
  public readonly pendingDeleteKey = signal<string | null>(null);
  /** Clé `${type}:${id}` de l'item en cours de suppression (requête en vol). */
  public readonly deletingKey = signal<string | null>(null);

  /** Modale de gel : true pendant la saisie du motif. */
  public readonly freezeModalOpen = signal(false);
  /** Action de gel/dégel en vol. */
  public readonly freezing = signal(false);

  private readonly platformId = inject(PLATFORM_ID);
  private readonly adminRequest = inject(AdminRequest);
  private readonly moderation = inject(ModerationService);
  private readonly authService = inject(AuthService);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly language = inject(LanguageService);
  private readonly translate = inject(TranslateService);
  private readonly destroyRef = inject(DestroyRef);

  /** True when the current admin outranks the displayed user. */
  public readonly canModerate = computed(() => {
    const target = this.user();
    return !!target && canActOn(this.authService.getUser()?.role, target.role);
  });

  public readonly isTargetAdmin = computed(() => this.user()?.role === Roles.Admin);
  public readonly isTargetUser = computed(() => this.user()?.role === Roles.User);
  public readonly isTargetModder = computed(() => this.user()?.role === Roles.Modder);
  /** Cible gelée (rôle BANNED). */
  public readonly isTargetFrozen = computed(() => this.user()?.role === Roles.Banned);
  /** Acteur MODDER+ pour câbler les actions de gel. */
  public readonly canModerateContent = computed(() => this.authService.isModderSignal());

  public readonly contentTotalPages = computed(() =>
    Math.max(1, Math.ceil(this.contentTotal() / this.contentPageSize))
  );

  public readonly contentRangeFrom = computed(() =>
    this.contentTotal() === 0 ? 0 : (this.contentPage() - 1) * this.contentPageSize + 1
  );

  public readonly contentRangeTo = computed(() =>
    Math.min(this.contentPage() * this.contentPageSize, this.contentTotal())
  );

  public ngOnInit(): void {
    // Aligné sur admin-users / profil : aucune requête HTTP ni
    // URL.createObjectURL (indisponible côté serveur) pendant le SSR.
    if (!isPlatformBrowser(this.platformId)) return;

    const email = this.route.snapshot.paramMap.get('email');
    if (!email) {
      this.error.set(this.translate.instant('admin.userDetail.errorEmailNotFound'));
      this.loading.set(false);
      return;
    }

    this.adminRequest.getUser(email)
      .pipe(finalize(() => this.loading.set(false)), takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (user) => {
          this.user.set(user);
          if (user.id != null) this.loadRecentActions(user.id);
        },
        error: (err: HttpErrorResponse) => {
          this.error.set(this.extractError(err, this.translate.instant('admin.userDetail.errorLoadProfile')));
        }
      });

    this.adminRequest.getUserPdp(email)
      .pipe(catchError(() => of(null)), takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (blob) => {
          if (blob) {
            this.userImage.set(URL.createObjectURL(blob));
          }
        }
      });
  }

  private loadRecentActions(userId: number): void {
    this.logsLoading.set(true);
    this.logsError.set(null);

    this.adminRequest.getAuditLogs({ userId, limit: this.recentActionsLimit })
      .pipe(finalize(() => this.logsLoading.set(false)), takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (page) => {
          this.recentActions.set(page.entries);
        },
        error: () => {
          this.logsError.set(this.translate.instant('admin.userDetail.errorLoadLogs'));
        }
      });
  }

  public statusClass(status?: number | null): string {
    if (status == null) return 'status-pill-off';
    if (status >= 500) return 'status-pill-danger';
    if (status >= 400) return 'status-pill-warning';
    return '';
  }

  /**
   * Mirrors the back-end PatchUserRole guards: the actor must strictly outrank
   * both the target's current role (canModerate) and the role being granted.
   */
  public canGrantRole(role: Role): boolean {
    return this.canModerate() && rank(this.authService.getUser()?.role) > rank(role);
  }

  public banUnban(ban = true): void {
    const target = this.user();
    if (!target || !this.canModerate()) return;

    this.adminRequest.banUser(target.email, ban)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => {
          this.user.update((u) => u ? { ...u, role: ban ? Roles.Banned : Roles.User } : u);
        },
        error: (err: HttpErrorResponse) => {
          this.error.set(this.extractError(err, this.translate.instant('admin.userDetail.errorBanStatus')));
        }
      });
  }

  public changeRole(role: Role): void {
    const target = this.user();
    if (!target || role === Roles.SuperAdmin) return;
    if (!this.canGrantRole(role)) return;

    const confirmed = confirm(this.translate.instant('admin.userDetail.confirmChangeRole', { role, email: target.email }));
    if (!confirmed) return;

    this.adminRequest.updateUserRole(target.email, role)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (res) => {
          this.user.update((u) => u ? { ...u, role: res.role } : u);
        },
        error: (err: HttpErrorResponse) => {
          this.error.set(this.extractError(err, this.translate.instant('admin.userDetail.errorChangeRole')));
        }
      });
  }

  public delete(): void {
    const target = this.user();
    if (!target || !this.canModerate()) return;

    const confirmed = confirm(this.translate.instant('admin.userDetail.confirmDelete', { email: target.email }));
    if (!confirmed) return;

    this.adminRequest.deleteUser(target.email)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => this.router.navigate(['/', this.language.current(), 'admin', 'users']),
        error: (err: HttpErrorResponse) => {
          this.error.set(this.extractError(err, this.translate.instant('admin.userDetail.errorDelete')));
        }
      });
  }

  // ===== Gel de compte (MODDER+) =====

  /** Ouvre la modale motif pour geler la cible (si l'acteur la surclasse). */
  public openFreezeModal(): void {
    if (!this.canModerate()) return;
    this.freezeModalOpen.set(true);
  }

  public cancelFreeze(): void {
    this.freezeModalOpen.set(false);
  }

  public confirmFreeze(reason: string): void {
    const target = this.user();
    if (!target || target.id == null || !this.canModerate()) return;

    this.freezing.set(true);
    this.moderation.freezeUser(target.id, reason)
      .pipe(finalize(() => {
        this.freezing.set(false);
        this.freezeModalOpen.set(false);
      }), takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => {
          this.user.update((u) => u ? {
            ...u,
            previousRole: u.role,
            role: Roles.Banned,
            frozenReason: reason,
            frozenAt: new Date().toISOString(),
          } : u);
        },
        error: (err: HttpErrorResponse) => {
          this.error.set(this.extractError(err, this.translate.instant('moderation.actionError')));
        }
      });
  }

  /** Dégèle la cible : le back restaure le rôle précédent. */
  public unfreeze(): void {
    const target = this.user();
    if (!target || target.id == null || !this.isTargetFrozen()) return;

    this.freezing.set(true);
    this.moderation.unfreezeUser(target.id)
      .pipe(finalize(() => this.freezing.set(false)), takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => {
          this.user.update((u) => u ? {
            ...u,
            role: u.previousRole || Roles.User,
            frozenReason: null,
            frozenAt: null,
            previousRole: null,
          } : u);
        },
        error: (err: HttpErrorResponse) => {
          this.error.set(this.extractError(err, this.translate.instant('moderation.actionError')));
        }
      });
  }

  // ===== Onglet Messages =====

  public selectTab(tab: 'details' | 'content'): void {
    if (this.activeTab() === tab) return;
    this.activeTab.set(tab);
    if (tab === 'content' && !this.contentLoaded() && this.user()?.id != null) {
      this.loadContent(1);
    }
  }

  public itemKey(item: UserContentItem): string {
    return `${item.type}:${item.id}`;
  }

  public contentLinkFor(item: UserContentItem): unknown[] | null {
    const lang = this.language.current();
    if ((item.type === 'topic' || item.type === 'comment') && item.topicSlug) {
      return ['/', lang, 'forum', item.topicSlug];
    }
    return null;
  }

  public goToContentPage(target: number): void {
    const bounded = Math.min(Math.max(1, target), this.contentTotalPages());
    if (bounded === this.contentPage() && this.contentLoaded()) return;
    this.loadContent(bounded);
  }

  public previousContent(): void { this.goToContentPage(this.contentPage() - 1); }
  public nextContent(): void { this.goToContentPage(this.contentPage() + 1); }

  public requestDelete(item: UserContentItem): void {
    if (item.isDeleted || !this.canModerate()) return;
    this.pendingDeleteKey.set(this.itemKey(item));
  }

  public cancelDelete(): void {
    this.pendingDeleteKey.set(null);
  }

  public confirmDelete(item: UserContentItem): void {
    if (item.isDeleted || !this.canModerate()) return;
    const key = this.itemKey(item);
    this.deletingKey.set(key);
    this.contentError.set(null);

    this.adminRequest.deleteContent(item.type, item.id)
      .pipe(finalize(() => {
        this.deletingKey.set(null);
        this.pendingDeleteKey.set(null);
      }), takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => {
          this.content.update((items) =>
            items.map((i) => i === item ? { ...i, isDeleted: true } : i)
          );
        },
        error: (err: HttpErrorResponse) => {
          this.contentError.set(this.extractError(err, this.translate.instant('admin.userContent.deleteError')));
        }
      });
  }

  private loadContent(page: number): void {
    const userId = this.user()?.id;
    if (userId == null) return;
    this.contentLoading.set(true);
    this.contentError.set(null);
    this.contentPage.set(page);

    this.adminRequest.getUserContent(userId, page, this.contentPageSize)
      .pipe(finalize(() => {
        this.contentLoading.set(false);
        this.contentLoaded.set(true);
      }), takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (res) => {
          this.content.set(res.items);
          this.contentTotal.set(res.total);
        },
        error: () => {
          this.contentError.set(this.translate.instant('admin.userContent.loadError'));
        }
      });
  }

  private extractError(error: HttpErrorResponse, fallback: string): string {
    const payload = error.error as { message?: string; missingCards?: string[]; missingCardIds?: number[] } | null;
    if (payload?.missingCards?.length) {
      return `${payload.message ?? fallback} (${payload.missingCards.join(', ')})`;
    }
    if (payload?.missingCardIds?.length) {
      return `${payload.message ?? fallback} (IDs: ${payload.missingCardIds.join(', ')})`;
    }
    return payload?.message ?? fallback;
  }
}
