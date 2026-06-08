import { CommonModule } from '@angular/common';
import { ChangeDetectionStrategy, Component, DestroyRef, inject } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { RouterModule } from '@angular/router';
import { catchError, EMPTY } from 'rxjs';
import { TranslateModule, TranslateService } from '@ngx-translate/core';

import { AuthService } from '../../../services/request/auth.service';
import { PasswordRequirement, ValidationService } from '../../../services/utils/validation.service';
import { PasswordInputComponent } from '../../shared/password-input/password-input.component';
import { PasswordStrengthDirective } from '../../../directives/password-strength.directive';
import { LocLinkPipe } from '../../../pipes/loc-link.pipe';
import { FormActionComponent } from '../../shared/form-action/form-action.component';
import { FormState } from '../../../services/forms/form-state';

@Component({
  selector: 'app-register',
  standalone: true,
  imports: [CommonModule, FormsModule, RouterModule, PasswordInputComponent, PasswordStrengthDirective, TranslateModule, LocLinkPipe, FormActionComponent],
  templateUrl: './register.component.html',
  styleUrl: './register.component.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
  providers: [FormState],
})
export class RegisterComponent {
  public email = '';
  public username = '';
  public password = '';
  public passwordConfirm = '';

  protected readonly state = inject(FormState);
  private readonly authService = inject(AuthService);
  private readonly validate = inject(ValidationService);
  private readonly translate = inject(TranslateService);
  private readonly destroyRef = inject(DestroyRef);

  public get passwordRequirements(): PasswordRequirement[] {
    return this.validate.passwordRequirements(this.password);
  }

  public get passwordsMatch(): boolean {
    return this.password === this.passwordConfirm;
  }

  public onSubmit(): void {
    this.state
      .run(this.authService.register(this.email, this.password, this.username), {
        errorMessage: this.translate.instant('auth.register.errorEmailTaken'),
      })
      .pipe(
        catchError((err) => {
          console.error('Erreur lors de l\'inscription :', err);
          return EMPTY;
        }),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe();
  }
}
