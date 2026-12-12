
import { ChangeDetectionStrategy, Component, DestroyRef, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { RouterModule } from '@angular/router';
import { catchError, EMPTY, switchMap } from 'rxjs';
import { TranslateModule, TranslateService } from '@ngx-translate/core';

import { AuthService } from '../../../../services/request/auth.service';
import { UserRequestService } from '../../../../services/request/user/user-request.service';
import { ValidationService } from '../../../../services/utils/validation.service';
import { SecurityRequestService } from '../../../../services/request/user/security-request.service';
import { LocLinkPipe } from '../../../../pipes/loc-link.pipe';
import { FormActionComponent } from '../../../shared/form-action/form-action.component';
import { FormState } from '../../../../services/forms/form-state';
import { credentialChangeError } from '../../../../services/forms/current-password-error';
import { PasswordInputComponent } from '../../../shared/password-input/password-input.component';

@Component({
  selector: 'app-edit-email',
  standalone: true,
  imports: [FormsModule, RouterModule, TranslateModule, LocLinkPipe, FormActionComponent, PasswordInputComponent],
  templateUrl: './edit-email.component.html',
  styleUrl: './edit-email.component.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
  providers: [FormState],
})
export class EditEmailComponent {
  public newEmail = '';
  public currentPassword = '';

  public readonly checking = signal(true);
  public readonly emailTaken = signal(false);
  public readonly submitted = signal(false);

  protected readonly state = inject(FormState);
  private readonly userRequest = inject(UserRequestService);
  private readonly auth = inject(AuthService);
  private readonly validate = inject(ValidationService);
  private readonly securityRequest = inject(SecurityRequestService);
  private readonly translate = inject(TranslateService);
  private readonly destroyRef = inject(DestroyRef);

  private checkTimeout: ReturnType<typeof setTimeout> | null = null;

  constructor() {
    this.destroyRef.onDestroy(() => {
      if (this.checkTimeout) {
        clearTimeout(this.checkTimeout);
      }
    });
  }

  public checkEmailAvailability(): void {
    this.checking.set(true);
    this.state.success.set(null);
    this.submitted.set(false);
    if (this.checkTimeout) {
      clearTimeout(this.checkTimeout);
    }

    this.checkTimeout = setTimeout(() => {
      if (!this.validate.validEmail(this.newEmail)) {
        this.state.error.set(this.translate.instant('profile.editEmail.invalidEmail'));
        this.checking.set(false);
        return;
      }

      this.securityRequest
        .getEmailAvailability(this.newEmail)
        .pipe(takeUntilDestroyed(this.destroyRef))
        .subscribe({
          next: (taken) => {
            this.emailTaken.set(taken);
            this.checking.set(false);
          },
          error: (err) => {
            console.log(err);
            this.state.error.set(this.translate.instant('profile.editEmail.checkError'));
            this.checking.set(false);
          },
        });
    }, 500);
  }

  public submit(): void {
    this.submitted.set(true);

    this.state
      .run(
        this.userRequest.patchUserEmail(this.newEmail, this.currentPassword).pipe(switchMap(() => this.auth.refresh())),
        {
          successMessage: this.translate.instant('profile.editEmail.success'),
          mapError: (err) => credentialChangeError(err, this.translate, 'profile.editEmail.error'),
          onSuccess: () => {
            this.currentPassword = '';
          },
        },
      )
      .pipe(
        catchError(() => {
          // Nouvel essai possible (mot de passe actuel mal saisi, par exemple).
          this.submitted.set(false);
          return EMPTY;
        }),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe();
  }
}
