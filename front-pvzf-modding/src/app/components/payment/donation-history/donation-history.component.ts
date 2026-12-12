import { CommonModule } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, OnInit, signal } from '@angular/core';
import { RouterModule } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { TranslateModule, TranslateService } from '@ngx-translate/core';

import { DonationService } from '../../../services/request/payment/donation.service';
import { LanguageService } from '../../../services/core/language';
import { ToastService } from '../../../services/toaster/toast.service';
import { RevealDirective } from '../../../directives/reveal.directive';
import { DonationStatus, DonationSummary, DonationType } from '../../../models/payment/donation.model';
import { LocLinkPipe } from '../../../pipes/loc-link.pipe';
import { apiErrorMessage } from '../../../core/api-error';

@Component({
  selector: 'app-donation-history',
  standalone: true,
  imports: [CommonModule, RouterModule, RevealDirective, TranslateModule,  LocLinkPipe],
  templateUrl: './donation-history.component.html',
  styleUrl: './donation-history.component.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class DonationHistoryComponent implements OnInit {
  public donations = signal<DonationSummary[]>([]);
  public loading = signal<boolean>(true);
  public portalLoading = signal<boolean>(false);
  public error = signal<string | null>(null);

  private donationService = inject(DonationService);
  private readonly language = inject(LanguageService);
  private toaster = inject(ToastService);
  private readonly translate = inject(TranslateService);

  public readonly hasActiveSubscription = computed(() =>
    this.donations().some(d => d.hasActiveSubscription)
  );

  public readonly totalContributedCents = computed(() =>
    this.donations()
      .filter(d => d.status === 'completed')
      .reduce((sum, d) => sum + d.amountCents, 0)
  );

  public readonly completedCount = computed(() =>
    this.donations().filter(d => d.status === 'completed').length
  );

  public ngOnInit(): void {
    this.loadDonations();
  }

  public async loadDonations(): Promise<void> {
    this.loading.set(true);
    this.error.set(null);
    try {
      const page = await firstValueFrom(this.donationService.getMyDonations());
      this.donations.set(page.items);
    } catch {
      this.error.set(this.translate.instant('payment.history.loadError'));
    } finally {
      this.loading.set(false);
    }
  }

  public async openPortal(): Promise<void> {
    this.portalLoading.set(true);
    try {
      const response = await firstValueFrom(this.donationService.createPortalSession({ language: this.language.current() }));
      window.location.href = response.url;
    } catch (err) {
      this.portalLoading.set(false);
      this.toaster.error(apiErrorMessage(err) ?? this.translate.instant('payment.history.portalError'));
    }
  }

  public typeLabel(type: DonationType): string {
    switch (type) {
      case 'subscription_monthly': return this.translate.instant('payment.donation.typeMonthly');
      case 'subscription_yearly': return this.translate.instant('payment.donation.typeYearly');
      default: return this.translate.instant('payment.donation.typeOneshot');
    }
  }

  public statusLabel(status: DonationStatus): string {
    switch (status) {
      case 'completed': return this.translate.instant('payment.history.statusCompleted');
      case 'pending': return this.translate.instant('payment.history.statusPending');
      case 'failed': return this.translate.instant('payment.history.statusFailed');
      case 'refunded': return this.translate.instant('payment.history.statusRefunded');
      case 'cancelled': return this.translate.instant('payment.history.statusCancelled');
      default: return status;
    }
  }
}
