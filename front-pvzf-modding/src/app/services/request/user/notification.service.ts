import { Injectable } from '@angular/core';
import { Observable } from 'rxjs';

import { AbstractRequestService } from '../abstract-request.service';
import { API } from '../api-endpoints';
import { PagedResult } from '../../../models/interface/paged';
import { NotificationDto } from '../../../models/user/notification.model';

/** Réponse de `GET /api/notifications/unread-count`. */
export interface UnreadCountDto {
  count: number;
}

/**
 * Accès REST au centre de notifications de l'utilisateur courant.
 * Toutes les routes sont authentifiées par cookie (cf. `AbstractRequestService`).
 */
@Injectable({
  providedIn: 'root',
})
export class NotificationService extends AbstractRequestService {

  public list(limit: number, offset: number): Observable<PagedResult<NotificationDto>> {
    return this.httpGet<PagedResult<NotificationDto>>(API.notifications.base, { limit, offset });
  }

  public unreadCount(): Observable<UnreadCountDto> {
    return this.httpGet<UnreadCountDto>(API.notifications.unreadCount);
  }

  public markRead(id: number): Observable<void> {
    return this.httpPost<void>(API.notifications.read(id));
  }

  public markAllRead(): Observable<void> {
    return this.httpPost<void>(API.notifications.readAll);
  }

  public clearAll(): Observable<void> {
    return this.httpDelete<void>(API.notifications.clearAll);
  }
}
