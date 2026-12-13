import { UserRequestService} from '../../../services/request/user/user-request.service';
import { ChangeDetectionStrategy, Component, DestroyRef, OnInit, PLATFORM_ID, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { AuthService } from '../../../services/request/auth.service';
import { UserModel } from '../../../models/user/user.model';
import {RouterModule} from '@angular/router';
import { CommonModule, isPlatformBrowser } from '@angular/common';
import { RevealDirective } from '../../../directives/reveal.directive';
import { ToastService } from '../../../services/toaster/toast.service';
import { SupporterBadgeComponent } from '../../shared/supporter-badge/supporter-badge.component';
import { DonationService } from '../../../services/request/payment/donation.service';
import { DonationType } from '../../../models/payment/donation.model';
import { of } from 'rxjs';
import { catchError, finalize } from 'rxjs/operators';
import { TranslateModule, TranslateService } from '@ngx-translate/core';
import { LocLinkPipe } from '../../../pipes/loc-link.pipe';
import { PvzfSpriteComponent } from '../../shared/pvzf-sprite/pvzf-sprite';

@Component({
  selector: 'app-profil',
  standalone: true,
  imports: [CommonModule, RouterModule, RevealDirective, SupporterBadgeComponent, TranslateModule,  LocLinkPipe, PvzfSpriteComponent],
  templateUrl: './profil.component.html',
  styleUrl: './profil.component.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ProfilComponent implements OnInit {

  public readonly loading = signal<boolean>(true);
  public readonly error = signal<string>('');
  public readonly slugCopied = signal<boolean>(false);

  public readonly user = signal<UserModel | null>(null);
  public readonly userImage = signal<string | null>(null);
  public readonly activeSubscriptionType = signal<DonationType | null>(null);

  private platformId = inject(PLATFORM_ID);
  private userRequest: UserRequestService = inject(UserRequestService);
  private authService: AuthService = inject(AuthService);
  private toaster: ToastService = inject(ToastService);
  private donationService: DonationService = inject(DonationService);
  private translate: TranslateService = inject(TranslateService);
  private destroyRef = inject(DestroyRef);
  private copyResetTimer: ReturnType<typeof setTimeout> | null = null;

  constructor() {
    this.destroyRef.onDestroy(() => {
      if (this.copyResetTimer) clearTimeout(this.copyResetTimer);
    });
  }

  public ngOnInit(): void {
    if (isPlatformBrowser(this.platformId)){
      this.userRequest.getUser()
        .pipe(finalize(() => this.loading.set(false)), takeUntilDestroyed(this.destroyRef))
        .subscribe({
          next: (response) => {
            this.user.set(response);
            if (response.supporterSince) this.loadActiveSubscription();
            if (response.hasAvatar !== false) this.loadUserImage();
          },
          error: (err) => {
            this.error.set(this.translate.instant('profile.main.errorLoad'));
            console.error(err);
          }
        });
    }
  }

  /** Photo uploadée : un échec laisse l'avatar par défaut (pas d'erreur non gérée). */
  private loadUserImage(): void {
    this.userRequest.getUserPdp()
      .pipe(catchError(() => of(null)), takeUntilDestroyed(this.destroyRef))
      .subscribe(blob => {
        if (blob && !this.userImage()) this.userImage.set(URL.createObjectURL(blob));
      });
  }

  private loadActiveSubscription(): void {
    this.donationService.getMyDonations()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (page) => {
          const active = page.items.find(d => d.hasActiveSubscription);
          this.activeSubscriptionType.set(active?.type ?? null);
        },
        error: () => {}
      });
  }

  public readonly subscriptionLabel = computed<string | null>(() => {
    switch (this.activeSubscriptionType()) {
      case 'subscription_monthly': return this.translate.instant('profile.main.subscriptionMonthly');
      case 'subscription_yearly': return this.translate.instant('profile.main.subscriptionYearly');
      default: return null;
    }
  });

  public onFileSelected(event: Event): void {
    const input = event.target as HTMLInputElement;

    if (!input.files || input.files.length === 0) {
      return;
    }

    const file = input.files[0];
    const previousImage = this.userImage();
    this.userImage.set(URL.createObjectURL(file));

    this.userRequest.patchUserPdp(file)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => this.toaster.success(this.translate.instant('profile.main.avatarUpdated')),
        error: (err) => {
          this.userImage.set(previousImage);
          this.toaster.error(err?.error?.message ?? this.translate.instant('profile.main.avatarError'));
        }
      });
  }

  public logout(): void {
    if (isPlatformBrowser(this.platformId)){
      this.authService.logout();
    }
  }

  public async copySlug(): Promise<void> {
    const slug = this.user()?.slug;
    if (!slug || !isPlatformBrowser(this.platformId)) return;

    try {
      if (navigator.clipboard?.writeText) {
        await navigator.clipboard.writeText(slug);
      } else {
        const textarea = document.createElement('textarea');
        textarea.value = slug;
        textarea.style.position = 'fixed';
        textarea.style.opacity = '0';
        document.body.appendChild(textarea);
        textarea.select();
        document.execCommand('copy');
        document.body.removeChild(textarea);
      }

      this.slugCopied.set(true);
      this.toaster.success(this.translate.instant('profile.main.slugCopied'));

      if (this.copyResetTimer) clearTimeout(this.copyResetTimer);
      this.copyResetTimer = setTimeout(() => { this.slugCopied.set(false); }, 2000);
    } catch {
      this.toaster.error(this.translate.instant('profile.main.slugCopyError'));
    }
  }
}
