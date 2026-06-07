import { Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { AbstractRequestService } from '../abstract-request.service';
import {
  CreateCheckoutRequest,
  CreateCheckoutResponse,
  DonationSummary,
  PortalSessionResponse,
  SupporterStatus,
} from '../../../models/payment/donation.model';

@Injectable({ providedIn: 'root' })
export class DonationService extends AbstractRequestService {
  private readonly url = this.baseUrl + '/donation';

  public createCheckout(body: CreateCheckoutRequest): Observable<CreateCheckoutResponse> {
    return this.request<CreateCheckoutResponse>('POST', `${this.url}/checkout`, body);
  }

  public getSupporterStatus(): Observable<SupporterStatus> {
    return this.request<SupporterStatus>('GET', `${this.url}/supporter-status`);
  }

  public getMyDonations(): Observable<DonationSummary[]> {
    return this.request<DonationSummary[]>('GET', `${this.url}/my-donations`);
  }

  public createPortalSession(): Observable<PortalSessionResponse> {
    return this.request<PortalSessionResponse>('POST', `${this.url}/portal`, {});
  }
}
