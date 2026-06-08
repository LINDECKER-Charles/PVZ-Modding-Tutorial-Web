import { UserRequestService} from '../../../services/request/user/user-request.service';
import { Component, OnInit, PLATFORM_ID, inject } from '@angular/core';
import { AuthService } from '../../../services/request/auth.service';
import { UserModel } from '../../../models/user/user.model';
import {RouterModule} from '@angular/router';
import { CommonModule, isPlatformBrowser } from '@angular/common';
import { RevealDirective } from '../../../directives/reveal.directive';
import { ToastService } from '../../../services/toaster/toast.service';
import { SupporterBadgeComponent } from '../../shared/supporter-badge/supporter-badge.component';
import { DonationService } from '../../../services/request/payment/donation.service';
import { DonationType } from '../../../models/payment/donation.model';
import { finalize } from 'rxjs/operators';
import { TranslateModule, TranslateService } from '@ngx-translate/core';
import { LocLinkPipe } from '../../../pipes/loc-link.pipe';

@Component({
  selector: 'app-profil',
  standalone: true,
  imports: [CommonModule, RouterModule, RevealDirective, SupporterBadgeComponent, TranslateModule,  LocLinkPipe],
  templateUrl: './profil.component.html',
  styleUrl: './profil.component.css'
})
export class ProfilComponent implements OnInit {

  public loading: boolean = true;
  public error: string = "";
  public slugCopied: boolean = false;

  public user: UserModel | null = null;
  public userImage: string | null = null;
  public activeSubscriptionType: DonationType | null = null;

  private platformId = inject(PLATFORM_ID);
  private userRequest: UserRequestService = inject(UserRequestService);
  private authService: AuthService = inject(AuthService);
  private toaster: ToastService = inject(ToastService);
  private donationService: DonationService = inject(DonationService);
  private translate: TranslateService = inject(TranslateService);
  private copyResetTimer: ReturnType<typeof setTimeout> | null = null;

  public ngOnInit(): void {
    if (isPlatformBrowser(this.platformId)){
      this.userRequest.getUser()
        .pipe(finalize(() => this.loading = false))
        .subscribe({
          next: (response) => {
            this.user = response;
            if (response.supporterSince) this.loadActiveSubscription();
          },
          error: (err) => {
            this.error = this.translate.instant('profile.main.errorLoad');
            console.error(err);
          }
        });
      this.userRequest.getUserPdp().subscribe(blob => {
        this.userImage = URL.createObjectURL(blob);
      });
    }
  }

  private loadActiveSubscription(): void {
    this.donationService.getMyDonations().subscribe({
      next: (donations) => {
        const active = donations.find(d => d.hasActiveSubscription);
        this.activeSubscriptionType = active?.type ?? null;
      },
      error: () => {}
    });
  }

  public get subscriptionLabel(): string | null {
    switch (this.activeSubscriptionType) {
      case 'subscription_monthly': return this.translate.instant('profile.main.subscriptionMonthly');
      case 'subscription_yearly': return this.translate.instant('profile.main.subscriptionYearly');
      default: return null;
    }
  }

  public onFileSelected(event: Event): void {
    const input = event.target as HTMLInputElement;

    if (!input.files || input.files.length === 0) {
      return;
    }

    const file = input.files[0];
    const previousImage = this.userImage;
    this.userImage = URL.createObjectURL(file);

    this.userRequest.patchUserPdp(file).subscribe({
      next: () => this.toaster.success(this.translate.instant('profile.main.avatarUpdated')),
      error: (err) => {
        this.userImage = previousImage;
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
    if (!this.user?.slug || !isPlatformBrowser(this.platformId)) return;

    try {
      if (navigator.clipboard?.writeText) {
        await navigator.clipboard.writeText(this.user.slug);
      } else {
        const textarea = document.createElement('textarea');
        textarea.value = this.user.slug;
        textarea.style.position = 'fixed';
        textarea.style.opacity = '0';
        document.body.appendChild(textarea);
        textarea.select();
        document.execCommand('copy');
        document.body.removeChild(textarea);
      }

      this.slugCopied = true;
      this.toaster.success(this.translate.instant('profile.main.slugCopied'));

      if (this.copyResetTimer) clearTimeout(this.copyResetTimer);
      this.copyResetTimer = setTimeout(() => { this.slugCopied = false; }, 2000);
    } catch {
      this.toaster.error(this.translate.instant('profile.main.slugCopyError'));
    }
  }
}
