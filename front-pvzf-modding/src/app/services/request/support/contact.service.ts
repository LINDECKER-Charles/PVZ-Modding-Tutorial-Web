import { Injectable } from '@angular/core';
import { Observable } from 'rxjs';

import { AbstractRequestService } from '../abstract-request.service';
import { API } from '../api-endpoints';
import {
  ContactRequestItem,
  ContactRequestStatus,
  ContactRequestType,
  CreateContactPayload,
} from '../../../models/support/contact.model';
import { ServiceResult } from '../../../models/user/friend.model';
import { PagedResult } from '../../../models/interface/paged';

/**
 * Formulaire de contact (feature 21) : soumission publique (anti-spam côté back :
 * RateLimit strict + honeypot) et back-office ADMIN+ (liste paginée + statut).
 */
@Injectable({
  providedIn: 'root',
})
export class ContactService extends AbstractRequestService {
  /** Soumet une demande de contact (signalement de problème ou feedback). */
  public submit(payload: CreateContactPayload): Observable<ServiceResult> {
    return this.httpPost<ServiceResult>(API.contact.submit, payload);
  }

  // --- Back-office (ADMIN+) ---------------------------------------------------

  /** Liste paginée des demandes. `type`/`status` omis -> pas de filtre serveur. */
  public getRequests(
    page: number = 1,
    pageSize: number = 20,
    type?: ContactRequestType,
    status?: ContactRequestStatus,
  ): Observable<PagedResult<ContactRequestItem>> {
    return this.httpGet<PagedResult<ContactRequestItem>>(API.adminContact.list, {
      page,
      pageSize,
      type: type || undefined,
      status: status || undefined,
    });
  }

  /** Change le statut d'une demande (marquer traité / rouvrir), audité côté back. */
  public setStatus(id: number, status: ContactRequestStatus): Observable<ServiceResult> {
    return this.httpPost<ServiceResult>(API.adminContact.status(id), { status });
  }
}
