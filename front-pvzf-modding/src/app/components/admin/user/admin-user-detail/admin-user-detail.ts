import {Component, OnInit, inject} from '@angular/core';
import {CommonModule} from '@angular/common';
import {ActivatedRoute, Router, RouterModule} from '@angular/router';
import {HttpErrorResponse} from '@angular/common/http';
import {catchError, of} from 'rxjs';
import {finalize} from 'rxjs/operators';
import {TranslateModule, TranslateService} from '@ngx-translate/core';
import {AdminRequest} from '../../../../services/request/admin/admin-request';
import {AuthService} from '../../../../services/request/auth.service';
import {UserModel} from '../../../../models/user/user.model';
import {AuditLogEntry} from '../../../../models/audit/audit-log.model';
import {Role, Roles, canActOn, rank} from '../../../../models/user/roles';
import {RevealDirective} from '../../../../directives/reveal.directive';

@Component({
  selector: 'app-admin-user-detail',
  standalone: true,
  imports: [CommonModule, RouterModule, TranslateModule, RevealDirective],
  templateUrl: './admin-user-detail.html',
  styleUrl: './admin-user-detail.css'
})
export class AdminUserDetail implements OnInit {
  public loading = true;
  public error = '';

  public user: UserModel | null = null;
  public userImage: string | null = null;

  public recentActions: AuditLogEntry[] = [];
  public logsLoading = false;
  public logsError: string | null = null;

  private readonly recentActionsLimit = 20;

  private readonly adminRequest = inject(AdminRequest);
  private readonly authService = inject(AuthService);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly translate = inject(TranslateService);

  public ngOnInit(): void {
    const email = this.route.snapshot.paramMap.get('email');
    if (!email) {
      this.error = this.translate.instant('admin.userDetail.errorEmailNotFound');
      this.loading = false;
      return;
    }

    this.adminRequest.getUser(email)
      .pipe(finalize(() => this.loading = false))
      .subscribe({
        next: (user) => {
          this.user = user;
          if (user.id != null) this.loadRecentActions(user.id);
        },
        error: (err: HttpErrorResponse) => {
          this.error = this.extractError(err, this.translate.instant('admin.userDetail.errorLoadProfile'));
        }
      });

    this.adminRequest.getUserPdp(email).pipe(catchError(() => of(null))).subscribe({
      next: (blob) => {
        if (blob) {
          this.userImage = URL.createObjectURL(blob);
        }
      }
    });
  }

  private loadRecentActions(userId: number): void {
    this.logsLoading = true;
    this.logsError = null;

    this.adminRequest.getAuditLogs({ userId, limit: this.recentActionsLimit })
      .pipe(finalize(() => this.logsLoading = false))
      .subscribe({
        next: (page) => {
          this.recentActions = page.entries;
        },
        error: () => {
          this.logsError = this.translate.instant('admin.userDetail.errorLoadLogs');
        }
      });
  }

  public statusClass(status?: number | null): string {
    if (status == null) return 'status-pill-off';
    if (status >= 500) return 'status-pill-danger';
    if (status >= 400) return 'status-pill-warning';
    return '';
  }

  /** True when the current admin outranks the displayed user. */
  public get canModerate(): boolean {
    return !!this.user && canActOn(this.authService.getUser()?.role, this.user.role);
  }

  public get isTargetAdmin(): boolean {
    return this.user?.role === Roles.Admin;
  }

  public get isTargetUser(): boolean {
    return this.user?.role === Roles.User;
  }

  public get isTargetModder(): boolean {
    return this.user?.role === Roles.Modder;
  }

  /**
   * Mirrors the back-end PatchUserRole guards: the actor must strictly outrank
   * both the target's current role (canModerate) and the role being granted.
   */
  public canGrantRole(role: Role): boolean {
    return this.canModerate && rank(this.authService.getUser()?.role) > rank(role);
  }

  public banUnban(ban = true): void {
    if (!this.user || !this.canModerate) return;

    this.adminRequest.banUser(this.user.email, ban).subscribe({
      next: () => {
        if (this.user) {
          this.user.role = ban ? Roles.Banned : Roles.User;
        }
      },
      error: (err: HttpErrorResponse) => {
        this.error = this.extractError(err, this.translate.instant('admin.userDetail.errorBanStatus'));
      }
    });
  }

  public changeRole(role: Role): void {
    if (!this.user || role === Roles.SuperAdmin) return;
    if (!this.canGrantRole(role)) return;

    const confirmed = confirm(this.translate.instant('admin.userDetail.confirmChangeRole', { role, email: this.user.email }));
    if (!confirmed) return;

    this.adminRequest.updateUserRole(this.user.email, role).subscribe({
      next: (res) => {
        if (this.user) this.user.role = res.role;
      },
      error: (err: HttpErrorResponse) => {
        this.error = this.extractError(err, this.translate.instant('admin.userDetail.errorChangeRole'));
      }
    });
  }

  public delete(): void {
    if (!this.user || !this.canModerate) return;

    const confirmed = confirm(this.translate.instant('admin.userDetail.confirmDelete', { email: this.user.email }));
    if (!confirmed) return;

    this.adminRequest.deleteUser(this.user.email).subscribe({
      next: () => this.router.navigate(['/admin/users']),
      error: (err: HttpErrorResponse) => {
        this.error = this.extractError(err, this.translate.instant('admin.userDetail.errorDelete'));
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
