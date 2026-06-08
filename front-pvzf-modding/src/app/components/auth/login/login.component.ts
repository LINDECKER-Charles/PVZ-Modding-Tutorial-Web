import { Component, inject } from '@angular/core';
import { RouterModule } from '@angular/router';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { finalize } from 'rxjs/operators';
import { TranslateModule, TranslateService } from '@ngx-translate/core';

import { AuthService } from '../../../services/request/auth.service';
import { RevealDirective } from '../../../directives/reveal.directive';
import { PasswordInputComponent } from '../../shared/password-input/password-input.component';
import { LocLinkPipe } from '../../../pipes/loc-link.pipe';

@Component({
  selector: 'app-login',
  standalone: true,
  imports: [CommonModule, FormsModule, RouterModule, RevealDirective, PasswordInputComponent, TranslateModule,  LocLinkPipe],
  templateUrl: './login.component.html',
  styleUrl: './login.component.css',
})
export class LoginComponent {
  public email = '';
  public password = '';
  public errorMessage = '';
  public isLoading = false;

  private readonly authService = inject(AuthService);
  private readonly translate = inject(TranslateService);

  public onSubmit(): void {
    this.isLoading = true;
    this.errorMessage = '';

    this.authService.login(this.email, this.password)
      .pipe(finalize(() => this.isLoading = false))
      .subscribe({
        next: () => {},
        error: (err) => {
          console.error('Erreur de connexion :', err);
          this.errorMessage = this.translate.instant('auth.login.errorInvalid');
        }
      });
  }
}
