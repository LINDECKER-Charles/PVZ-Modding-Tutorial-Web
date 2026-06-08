import { Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { AbstractRequestService } from '../abstract-request.service';
import { API } from '../api-endpoints';
import { ModerationDashboard } from '../../../models/moderation/moderation.model';

@Injectable({
  providedIn: 'root',
})
export class ModerationService extends AbstractRequestService {

  /** Tableau de bord MODDER+ (drafts perso, à relire pour ADMIN+, récemment mis à jour). */
  public getDashboard(): Observable<ModerationDashboard> {
    return this.httpGet<ModerationDashboard>(API.moderation.dashboard);
  }
}
