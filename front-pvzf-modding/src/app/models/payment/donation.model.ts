export type DonationType = 'oneshot' | 'subscription_monthly' | 'subscription_yearly';

export type DonationStatus = 'pending' | 'completed' | 'failed' | 'refunded' | 'cancelled';

export interface CreateCheckoutRequest {
  amountCents: number;
  type: DonationType;
  email?: string | null;
}

export interface CreateCheckoutResponse {
  url: string;
}

export interface SupporterStatus {
  isSupporter: boolean;
  since?: string | null;
  durationDays?: number | null;
}

export interface DonationSummary {
  id: number;
  amountCents: number;
  currency: string;
  type: DonationType;
  status: DonationStatus;
  createdAt: string;
  completedAt?: string | null;
  hasActiveSubscription: boolean;
}

export interface PortalSessionResponse {
  url: string;
}
