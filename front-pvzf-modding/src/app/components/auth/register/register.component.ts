import { CommonModule } from '@angular/common';
import { Component, inject } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterModule } from '@angular/router';
import { finalize } from 'rxjs/operators';
import { TranslateModule, TranslateService } from '@ngx-translate/core';

import { AuthService } from '../../../services/request/auth.service';
import { PasswordRequirement, ValidationService } from '../../../services/utils/validation.service';
import { RevealDirective } from '../../../directives/reveal.directive';
import { PasswordInputComponent } from '../../shared/password-input/password-input.component';
import { LocLinkPipe } from '../../../pipes/loc-link.pipe';

@Component({
  selector: 'app-register',
  standalone: true,
  imports: [CommonModule, FormsModule, RouterModule, RevealDirective, PasswordInputComponent, TranslateModule,  LocLinkPipe],
  templateUrl: './register.component.html',
  styleUrl: './register.component.css'
})
export class RegisterComponent {
  public email = '';
  public username = '';
  public password = '';
  public passwordConfirm = '';
  public errorMessage = '';
  public isLoading = false;

  private readonly authService = inject(AuthService);
  private readonly validate = inject(ValidationService);
  private readonly translate = inject(TranslateService);

  public get passwordRequirements(): PasswordRequirement[] {
    return this.validate.passwordRequirements(this.password);
  }

  public get isPasswordValid(): boolean {
    return this.validate.validPassword(this.password);
  }

  public get passwordsMatch(): boolean {
    return this.password === this.passwordConfirm;
  }

  public onSubmit(): void {
    if (!this.validate.validPassword(this.password)) {
      this.errorMessage = this.translate.instant('auth.register.errorWeakPassword');
      return;
    }

    this.isLoading = true;
    this.errorMessage = '';

    this.authService.register(this.email, this.password, this.username)
      .pipe(finalize(() => this.isLoading = false))
      .subscribe({
        next: () => {},
        error: (err) => {
          console.error('Erreur lors de l\'inscription :', err);
          this.errorMessage = this.translate.instant('auth.register.errorEmailTaken');
        }
      });
  }
}
