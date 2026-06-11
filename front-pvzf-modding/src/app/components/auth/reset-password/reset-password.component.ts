import { CommonModule } from '@angular/common';
import { ChangeDetectionStrategy, Component, DestroyRef, inject, OnInit, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, RouterModule } from '@angular/router';
import { catchError, EMPTY } from 'rxjs';
import { TranslateModule, TranslateService } from '@ngx-translate/core';

import { SecurityRequestService } from '../../../services/request/user/security-request.service';
import { PasswordInputComponent } from '../../shared/password-input/password-input.component';
import { LocLinkPipe } from '../../../pipes/loc-link.pipe';
import { FormActionComponent } from '../../shared/form-action/form-action.component';
import { FormState } from '../../../services/forms/form-state';
import { PvzfSpriteComponent } from '../../shared/pvzf-sprite/pvzf-sprite';

@Component({
  selector: 'app-reset-password',
  standalone: true,
  imports: [CommonModule, RouterModule, FormsModule, PasswordInputComponent, TranslateModule, LocLinkPipe, FormActionComponent, PvzfSpriteComponent],
  templateUrl: './reset-password.component.html',
  styleUrl: './reset-password.component.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
  providers: [FormState],
})
export class ResetPasswordComponent implements OnInit {
  public readonly passwordMismatch = signal(false);
  public password = '';
  public confirmPassword = '';

  protected readonly state = inject(FormState);
  private readonly securityService = inject(SecurityRequestService);
  private readonly route = inject(ActivatedRoute);
  private readonly translate = inject(TranslateService);
  private readonly destroyRef = inject(DestroyRef);

  public get leadKey(): string {
    return this.state.success() ? 'auth.resetPassword.leadSuccess' : 'auth.resetPassword.lead';
  }

  public ngOnInit(): void {
    const token = this.route.snapshot.queryParamMap.get('token');
    if (!token) {
      console.log('No token provided, redirecting to login.');
    }
  }

  public onSumbit(): void {
    const token = this.route.snapshot.queryParamMap.get('token');
    if (!token) {
      this.state.error.set(this.translate.instant('auth.resetPassword.errorNoToken'));
      return;
    }
    if (this.password !== this.confirmPassword) {
      this.passwordMismatch.set(true);
      return;
    }
    this.passwordMismatch.set(false);

    this.state
      .run(this.securityService.changePassword(token, this.password), {
        successMessage: this.translate.instant('auth.resetPassword.successMessage'),
        errorMessage: this.translate.instant('auth.resetPassword.errorInvalidSession'),
      })
      .pipe(
        catchError(() => EMPTY),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe();
  }
}
