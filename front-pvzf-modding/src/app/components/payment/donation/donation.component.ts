
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterModule } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { TranslateModule, TranslateService } from '@ngx-translate/core';

import { DonationService } from '../../../services/request/payment/donation.service';
import { AuthService } from '../../../services/request/auth.service';
import { LanguageService } from '../../../services/core/language';
import { ToastService } from '../../../services/toaster/toast.service';
import { RevealDirective } from '../../../directives/reveal.directive';
import { DonationType } from '../../../models/payment/donation.model';
import { apiErrorMessage } from '../../../core/api-error';
import {
  DonationPreset,
  MONTHLY_PRESETS,
  ONESHOT_PRESETS,
  YEARLY_PRESETS,
} from '../../../config/donation.config';

@Component({
  selector: 'app-donation',
  standalone: true,
  imports: [FormsModule, RouterModule, RevealDirective, TranslateModule],
  templateUrl: './donation.component.html',
  styleUrl: './donation.component.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class DonationComponent {
  public type = signal<DonationType>('oneshot');
  public amount = signal<number>(5);
  public email = signal<string>('');
  public isLoading = signal<boolean>(false);

  private donationService = inject(DonationService);
  private authService = inject(AuthService);
  private readonly language = inject(LanguageService);
  private toaster = inject(ToastService);
  private readonly translate = inject(TranslateService);

  public readonly isLogged = this.authService.isLoggedSignal;

  public readonly oneshotPresets: readonly DonationPreset[] = ONESHOT_PRESETS;
  public readonly monthlyPresets: readonly DonationPreset[] = MONTHLY_PRESETS;
  public readonly yearlyPresets: readonly DonationPreset[] = YEARLY_PRESETS;

  public readonly presets = computed<readonly DonationPreset[]>(() => {
    switch (this.type()) {
      case 'subscription_monthly': return this.monthlyPresets;
      case 'subscription_yearly': return this.yearlyPresets;
      default: return this.oneshotPresets;
    }
  });

  public setType(type: DonationType): void {
    this.type.set(type);
    const presets = this.presets();
    this.amount.set(presets.find(p => p.highlight)?.amount ?? presets[0].amount);
  }

  public setPreset(amount: number): void {
    this.amount.set(amount);
  }

  public onAmountInput(event: Event): void {
    const raw = (event.target as HTMLInputElement).value;
    const num = parseFloat(raw);
    if (Number.isFinite(num) && num >= 0) this.amount.set(num);
  }

  public readonly label = computed<string>(() => {
    switch (this.type()) {
      case 'subscription_monthly': return this.translate.instant('payment.donation.perMonth');
      case 'subscription_yearly': return this.translate.instant('payment.donation.perYear');
      default: return '';
    }
  });

  public async submit(): Promise<void> {
    const amountCents = Math.round(this.amount() * 100);

    if (amountCents < 100 || amountCents > 50000) {
      this.toaster.error(this.translate.instant('payment.donation.amountOutOfRange'));
      return;
    }

    const logged = this.isLogged();
    // Anonyme sans e-mail : Stripe le demande sur sa propre page.
    const email = this.email().trim();

    this.isLoading.set(true);
    try {
      const response = await firstValueFrom(
        this.donationService.createCheckout({
          amountCents,
          type: this.type(),
          email: !logged && email ? email : null,
          language: this.language.current(),
        })
      );
      window.location.href = response.url;
    } catch (err) {
      this.isLoading.set(false);
      this.toaster.error(apiErrorMessage(err) ?? this.translate.instant('payment.donation.checkoutError'));
    }
  }
}
