import { CommonModule } from '@angular/common';
import { Component, computed, inject, signal } from '@angular/core';
import { RouterModule } from '@angular/router';
import { firstValueFrom } from 'rxjs';

import { DonationService } from '../../../services/request/payment/donation.service';
import { ToastService } from '../../../services/toaster/toast.service';
import { RevealDirective } from '../../../directives/reveal.directive';
import { DonationStatus, DonationSummary, DonationType } from '../../../models/payment/donation.model';

@Component({
  selector: 'app-donation-history',
  standalone: true,
  imports: [CommonModule, RouterModule, RevealDirective],
  templateUrl: './donation-history.component.html',
  styleUrl: './donation-history.component.css',
})
export class DonationHistoryComponent {
  public donations = signal<DonationSummary[]>([]);
  public loading = signal<boolean>(true);
  public portalLoading = signal<boolean>(false);
  public error = signal<string | null>(null);

  private donationService = inject(DonationService);
  private toaster = inject(ToastService);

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
      const donations = await firstValueFrom(this.donationService.getMyDonations());
      this.donations.set(donations);
    } catch {
      this.error.set('Impossible de charger vos dons.');
    } finally {
      this.loading.set(false);
    }
  }

  public async openPortal(): Promise<void> {
    this.portalLoading.set(true);
    try {
      const response = await firstValueFrom(this.donationService.createPortalSession());
      window.location.href = response.url;
    } catch (err: any) {
      this.portalLoading.set(false);
      this.toaster.error(err?.error?.message ?? 'Impossible d\'ouvrir le portail Stripe.');
    }
  }

  public typeLabel(type: DonationType): string {
    switch (type) {
      case 'subscription_monthly': return 'Mensuel';
      case 'subscription_yearly': return 'Annuel';
      default: return 'Don unique';
    }
  }

  public statusLabel(status: DonationStatus): string {
    switch (status) {
      case 'completed': return 'Payé';
      case 'pending': return 'En attente';
      case 'failed': return 'Échoué';
      case 'refunded': return 'Remboursé';
      case 'cancelled': return 'Annulé';
      default: return status;
    }
  }
}
