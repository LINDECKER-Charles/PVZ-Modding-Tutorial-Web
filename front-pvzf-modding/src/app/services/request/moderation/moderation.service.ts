import { Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { AbstractRequestService } from '../abstract-request.service';
import { API } from '../api-endpoints';
import {
  ModerationDashboard,
  ReportItem,
  ReportStatus,
  ReportTargetType,
} from '../../../models/moderation/moderation.model';
import { ServiceResult } from '../../../models/user/friend.model';
import { PagedResult } from '../../../models/interface/paged';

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

  // --- Feature 34 : signalements (création) ----------------------------------

  /** Signale un commentaire (motif obligatoire, anti-doublon + RateLimit côté back). */
  public reportComment(id: number, reason: string): Observable<ServiceResult> {
    return this.httpPost<ServiceResult>(API.comments.report(id), { reason });
  }

  /** Signale un message privé (motif obligatoire, anti-doublon + RateLimit côté back). */
  public reportMessage(id: number, reason: string): Observable<ServiceResult> {
    return this.httpPost<ServiceResult>(API.messages.report(id), { reason });
  }

  // --- Feature 34 : file des signalements (MODÉRATEUR+) ----------------------

  /** File unifiée paginée. `status`/`type` à `'all'` côté UI -> omis (pas de filtre). */
  public getReports(
    page: number = 1,
    pageSize: number = 20,
    status?: ReportStatus,
    type?: ReportTargetType,
  ): Observable<PagedResult<ReportItem>> {
    return this.httpGet<PagedResult<ReportItem>>(API.adminReports.list, {
      page,
      pageSize,
      status: status || undefined,
      type: type || undefined,
    });
  }

  /** Marque un signalement comme traité (note de traitement optionnelle, audité). */
  public resolveReport(id: number, note?: string): Observable<ServiceResult> {
    return this.httpPost<ServiceResult>(API.adminReports.resolve(id), { note: note || undefined });
  }

  /** Rejette un signalement (note de traitement optionnelle, audité). */
  public rejectReport(id: number, note?: string): Observable<ServiceResult> {
    return this.httpPost<ServiceResult>(API.adminReports.reject(id), { note: note || undefined });
  }
}
