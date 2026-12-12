
import { ChangeDetectionStrategy, Component, DestroyRef, inject } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { RouterModule } from '@angular/router';
import { catchError, EMPTY } from 'rxjs';
import { TranslateModule, TranslateService } from '@ngx-translate/core';

import { UserRequestService } from '../../../../services/request/user/user-request.service';
import { PasswordRequirement, ValidationService } from '../../../../services/utils/validation.service';
import { PasswordInputComponent } from '../../../shared/password-input/password-input.component';
import { PasswordStrengthDirective } from '../../../../directives/password-strength.directive';
import { LocLinkPipe } from '../../../../pipes/loc-link.pipe';
import { FormActionComponent } from '../../../shared/form-action/form-action.component';
import { FormState } from '../../../../services/forms/form-state';
import { credentialChangeError } from '../../../../services/forms/current-password-error';

@Component({
  selector: 'app-edit-password',
  standalone: true,
  imports: [FormsModule, RouterModule, PasswordInputComponent, PasswordStrengthDirective, TranslateModule, LocLinkPipe, FormActionComponent],
  templateUrl: './edit-password.component.html',
  styleUrl: './edit-password.component.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
  providers: [FormState],
})
export class EditPasswordComponent {
  public currentPassword = '';
  public password = '';
  public confirmPassword = '';

  protected readonly state = inject(FormState);
  private readonly userRequest = inject(UserRequestService);
  private readonly validate = inject(ValidationService);
  private readonly translate = inject(TranslateService);
  private readonly destroyRef = inject(DestroyRef);

  public get passwordRequirements(): PasswordRequirement[] {
    return this.validate
      .passwordRequirements(this.password)
      .map((r) => ({ ...r, label: this.translate.instant(`profile.editPassword.req.${r.key}`) }));
  }

  public get passwordsMatch(): boolean {
    return this.password === this.confirmPassword;
  }

  public onSubmit(): void {
    if (this.password !== this.confirmPassword) {
      this.state.error.set(this.translate.instant('profile.editPassword.errorMismatch'));
      return;
    }

    this.state
      .run(this.userRequest.patchUserPassword(this.password, this.currentPassword), {
        successMessage: this.translate.instant('profile.editPassword.success'),
        mapError: (err) => credentialChangeError(err, this.translate, 'profile.editPassword.error'),
        onSuccess: () => {
          this.currentPassword = '';
          this.password = '';
          this.confirmPassword = '';
        },
      })
      .pipe(
        catchError(() => EMPTY),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe();
  }
}
