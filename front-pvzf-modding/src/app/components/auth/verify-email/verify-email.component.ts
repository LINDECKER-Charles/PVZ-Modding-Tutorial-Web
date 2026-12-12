import { isPlatformBrowser } from '@angular/common';
import { ChangeDetectionStrategy, Component, DestroyRef, inject, OnInit, PLATFORM_ID, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ActivatedRoute, RouterModule } from '@angular/router';
import { TranslateModule, TranslateService } from '@ngx-translate/core';

import { SecurityRequestService } from '../../../services/request/user/security-request.service';
import { RevealDirective } from '../../../directives/reveal.directive';
import { LocLinkPipe } from '../../../pipes/loc-link.pipe';
import { PvzfSpriteComponent } from '../../shared/pvzf-sprite/pvzf-sprite';
import { linkToken } from '../../../services/utils/link-token';

@Component({
  selector: 'app-verify-email',
  standalone: true,
  imports: [RouterModule, RevealDirective, TranslateModule, LocLinkPipe, PvzfSpriteComponent],
  templateUrl: './verify-email.component.html',
  styleUrl: './verify-email.component.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class VerifyEmailComponent implements OnInit {
  public readonly loading = signal(true);
  public readonly errorMessage = signal<string | null>(null);
  public readonly successMessage = signal<string | null>(null);

  private readonly platformId = inject(PLATFORM_ID);
  private readonly securityRequest = inject(SecurityRequestService);
  private readonly route = inject(ActivatedRoute);
  private readonly translate = inject(TranslateService);
  private readonly destroyRef = inject(DestroyRef);

  public ngOnInit(): void {
    if (!isPlatformBrowser(this.platformId)) {
      return;
    }

    const token = linkToken(this.route.snapshot);
    if (!token) {
      this.loading.set(false);
      this.errorMessage.set(this.translate.instant('auth.verifyEmail.errorNoToken'));
      return;
    }

    this.securityRequest
      .verifyEmail(token)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (response) => {
          this.loading.set(false);
          this.successMessage.set(response.message);
        },
        error: (error) => {
          this.loading.set(false);
          const message = (error as { error?: { message?: string } })?.error?.message;
          this.errorMessage.set(message ?? this.translate.instant('auth.verifyEmail.errorGeneric'));
        },
      });
  }
}
