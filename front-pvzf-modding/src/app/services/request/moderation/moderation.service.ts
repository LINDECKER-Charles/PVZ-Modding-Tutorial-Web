import { Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { AbstractRequestService } from '../abstract-request.service';
import { ModerationDashboard } from '../../../models/moderation/moderation.model';

@Injectable({
  providedIn: 'root',
})
export class ModerationService extends AbstractRequestService {

  private readonly moderationUrl = `${this.baseUrl}/moderation`;

  /** Tableau de bord MODDER+ (drafts perso, à relire pour ADMIN+, récemment mis à jour). */
  public getDashboard(): Observable<ModerationDashboard> {
    return this.request<ModerationDashboard>('GET', `${this.moderationUrl}/dashboard`);
  }
}
