import { CommonModule } from '@angular/common';
import { ChangeDetectionStrategy, Component, DestroyRef, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { RouterModule } from '@angular/router';
import { catchError, EMPTY } from 'rxjs';
import { TranslateModule, TranslateService } from '@ngx-translate/core';

import { SecurityRequestService } from '../../../services/request/user/security-request.service';
import { FormActionComponent } from '../../shared/form-action/form-action.component';
import { FormState } from '../../../services/forms/form-state';
import { PvzfSpriteComponent } from '../../shared/pvzf-sprite/pvzf-sprite';

@Component({
  selector: 'app-forgot-password',
  standalone: true,
  imports: [CommonModule, FormsModule, RouterModule, TranslateModule, FormActionComponent, PvzfSpriteComponent],
  templateUrl: './forgot-password.component.html',
  styleUrl: './forgot-password.component.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
  providers: [FormState],
})
export class ForgotPasswordComponent {
  public email = '';
  public readonly cooldown = signal(0);

  protected readonly state = inject(FormState);
  private readonly securityService = inject(SecurityRequestService);
  private readonly translate = inject(TranslateService);
  private readonly destroyRef = inject(DestroyRef);

  private cooldownInterval: ReturnType<typeof setInterval> | null = null;

  constructor() {
    this.destroyRef.onDestroy(() => this.clearCooldown());
  }

  public onSubmit(): void {
    this.state
      .run(this.securityService.sendPasswordResetEmail(this.email), {
        successMessage: this.translate.instant('auth.forgotPassword.successMessage'),
        errorMessage: this.translate.instant('auth.forgotPassword.errorTooManyAttempts'),
        onSuccess: () => this.startCooldown(90),
      })
      .pipe(
        catchError((err) => {
          console.error(err);
          this.startCooldown(30);
          return EMPTY;
        }),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe();
  }

  private startCooldown(seconds: number): void {
    this.clearCooldown();
    this.cooldown.set(seconds);
    this.cooldownInterval = setInterval(() => {
      this.cooldown.update((v) => v - 1);
      if (this.cooldown() <= 0) {
        this.clearCooldown();
      }
    }, 1000);
  }

  private clearCooldown(): void {
    if (this.cooldownInterval) {
      clearInterval(this.cooldownInterval);
      this.cooldownInterval = null;
    }
  }
}
