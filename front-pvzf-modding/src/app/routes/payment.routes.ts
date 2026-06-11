import { Routes } from '@angular/router';

import { DonationComponent } from '../components/payment/donation/donation.component';
import { DonationCancelComponent } from '../components/payment/donation-cancel/donation-cancel.component';
import { DonationHistoryComponent } from '../components/payment/donation-history/donation-history.component';
import { DonationSuccessComponent } from '../components/payment/donation-success/donation-success.component';
import { authGuard } from '../guards/auth.guard';
import { seo } from './seo';

/**
 * Domaine paiement (dons), monté en lazy sous le préfixe `donation` par
 * `app.routes.ts` (qui porte les données SEO de la racine, héritées par
 * l'enfant `path: ''`). Les retours Stripe et l'historique sont noindex.
 */
export const PAYMENT_ROUTES: Routes = [
  { path: '', component: DonationComponent },
  {
    path: 'success',
    component: DonationSuccessComponent,
    ...seo('seo.donationSuccess.title', null, '/donation/success', {
      indexable: false,
    }),
  },
  {
    path: 'cancel',
    component: DonationCancelComponent,
    ...seo('seo.donationCancel.title', null, '/donation/cancel', {
      indexable: false,
    }),
  },
  {
    path: 'history',
    component: DonationHistoryComponent,
    canActivate: [authGuard],
    ...seo('seo.donationHistory.title', null, '/donation/history', {
      indexable: false,
    }),
  },
];
