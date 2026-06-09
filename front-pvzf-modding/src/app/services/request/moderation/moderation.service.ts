import { Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { AbstractRequestService } from '../abstract-request.service';
import { API } from '../api-endpoints';
import { ModerationDashboard } from '../../../models/moderation/moderation.model';
import { ServiceResult } from '../../../models/user/friend.model';

@Injectable({
  providedIn: 'root',
})
export class ModerationService extends AbstractRequestService {

  /** Tableau de bord MODDER+ (drafts perso, à relire pour ADMIN+, récemment mis à jour). */
  public getDashboard(): Observable<ModerationDashboard> {
    return this.httpGet<ModerationDashboard>(API.moderation.dashboard);
  }

  // --- Gel de compte (MODDER+) -----------------------------------------------

  /** Gèle un compte (rôle -> BANNED). Motif obligatoire (audité + notifié). */
  public freezeUser(userId: number, reason: string): Observable<ServiceResult> {
    return this.httpPost<ServiceResult>(API.moderation.freezeUser(userId), { reason });
  }

  /** Dégèle un compte (restaure le rôle précédent côté back). */
  public unfreezeUser(userId: number): Observable<ServiceResult> {
    return this.httpPost<ServiceResult>(API.moderation.unfreezeUser(userId));
  }

  // --- Masquage de contenu (MODDER+) -----------------------------------------

  public hideTopic(id: number, reason: string): Observable<ServiceResult> {
    return this.httpPost<ServiceResult>(API.moderation.hideTopic(id), { reason });
  }

  public unhideTopic(id: number): Observable<ServiceResult> {
    return this.httpPost<ServiceResult>(API.moderation.unhideTopic(id));
  }

  public hideComment(id: number, reason: string): Observable<ServiceResult> {
    return this.httpPost<ServiceResult>(API.moderation.hideComment(id), { reason });
  }

  public unhideComment(id: number): Observable<ServiceResult> {
    return this.httpPost<ServiceResult>(API.moderation.unhideComment(id));
  }
}
