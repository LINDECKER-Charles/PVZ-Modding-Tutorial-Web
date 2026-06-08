import { CommonModule, isPlatformBrowser } from '@angular/common';
import { ChangeDetectionStrategy, Component, DestroyRef, inject, OnInit, PLATFORM_ID, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { RouterModule } from '@angular/router';
import { catchError, EMPTY } from 'rxjs';
import { TranslateModule, TranslateService } from '@ngx-translate/core';

import { SecurityRequestService } from '../../../services/request/user/security-request.service';
import { LocLinkPipe } from '../../../pipes/loc-link.pipe';
import { FormActionComponent } from '../../shared/form-action/form-action.component';
import { FormState } from '../../../services/forms/form-state';

@Component({
  selector: 'app-confirm-email',
  standalone: true,
  imports: [CommonModule, RouterModule, TranslateModule, LocLinkPipe, FormActionComponent],
  templateUrl: './confirm-email.component.html',
  styleUrl: './confirm-email.component.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
  providers: [FormState],
})
export class ConfirmEmailComponent implements OnInit {
  public readonly cooldown = signal(0);

  protected readonly state = inject(FormState);
  private readonly platformId = inject(PLATFORM_ID);
  private readonly securityRequest = inject(SecurityRequestService);
  private readonly translate = inject(TranslateService);
  private readonly destroyRef = inject(DestroyRef);

  private cooldownInterval: ReturnType<typeof setInterval> | null = null;

  constructor() {
    this.destroyRef.onDestroy(() => this.clearCooldown());
  }

  public ngOnInit(): void {
    this.sendVerificationEmail();
  }

  public resendEmail(): void {
    if (this.cooldown() > 0) {
      return;
    }
    this.sendVerificationEmail();
  }

  private sendVerificationEmail(): void {
    if (!isPlatformBrowser(this.platformId)) {
      return;
    }

    this.state
      .run(this.securityRequest.sendVerificationEmail(), {
        onSuccess: (response) => {
          this.state.success.set(response.message);
          this.startCooldown(30);
        },
        mapError: (error) =>
          (error as { error?: { message?: string } })?.error?.message ??
          this.translate.instant('auth.confirmEmail.errorTooManyRequests'),
      })
      .pipe(
        catchError(() => {
          this.startCooldown(10);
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
