import { Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { AbstractRequestService } from '../abstract-request.service';
import { API } from '../api-endpoints';
import { PagedResult } from '../../../models/interface/paged';
import {
  CreateCheckoutRequest,
  CreateCheckoutResponse,
  CreatePortalRequest,
  DonationSummary,
  PortalSessionResponse,
  SupporterStatus,
} from '../../../models/payment/donation.model';

@Injectable({ providedIn: 'root' })
export class DonationService extends AbstractRequestService {

  public createCheckout(body: CreateCheckoutRequest): Observable<CreateCheckoutResponse> {
    return this.httpPost<CreateCheckoutResponse>(API.donation.checkout, body);
  }

  public getSupporterStatus(): Observable<SupporterStatus> {
    return this.httpGet<SupporterStatus>(API.donation.supporterStatus);
  }

  /**
   * Donations de l'utilisateur courant, paginées.
   * Défauts back : limit 20 / offset 0 (limit plafonnée à 100 côté serveur).
   */
  public getMyDonations(limit = 20, offset = 0): Observable<PagedResult<DonationSummary>> {
    return this.httpGet<PagedResult<DonationSummary>>(API.donation.myDonations, { limit, offset });
  }

  public createPortalSession(body: CreatePortalRequest = {}): Observable<PortalSessionResponse> {
    return this.httpPost<PortalSessionResponse>(API.donation.portal, body);
  }
}
