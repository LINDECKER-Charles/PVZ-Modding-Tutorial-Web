import { Injectable } from '@angular/core';
import { HttpParams } from '@angular/common/http';
import { AbstractRequestService } from '../abstract-request.service';
import { API } from '../api-endpoints';
import { UserModel } from '../../../models/user/user.model';
import { Role, Roles } from '../../../models/user/roles';
import { AuditLogPage, AuditLogQuery } from '../../../models/audit/audit-log.model';
import { AdminUsersFilters, PagedResult } from '../../../models/interface/paged';
import { AdminModerationQueue } from '../../../models/admin/admin-moderation.model';
import { UserContentPage, UserContentType } from '../../../models/admin/admin-user-content.model';
import { Observable } from 'rxjs';

@Injectable({
  providedIn: 'root',
})
export class AdminRequest extends AbstractRequestService {

  public getUsers(
    limit: number = 20,
    offset: number = 0,
    filters: AdminUsersFilters = {}
  ): Observable<PagedResult<UserModel>> {
    return this.httpGet<PagedResult<UserModel>>(API.admin.base, {
      limit,
      offset,
      search: filters.search?.trim() || undefined,
      role: filters.role || undefined,
      verified: filters.verified != null ? filters.verified : undefined,
    });
  }

  public getUser(email: string): Observable<UserModel> {
    return this.httpGet<UserModel>(API.admin.byEmail(encodeURIComponent(email)));
  }

  public updateUserRole(email: string, role: Role): Observable<{ message: string; role: string }> {
    return this.httpPatch<{ message: string; role: string }>(
      API.admin.role(encodeURIComponent(email)),
      { role }
    );
  }

  public banUser(email: string, ban: boolean = true): Observable<{ message: string; role: string }> {
    return this.updateUserRole(email, ban ? Roles.Banned : Roles.User);
  }

  public deleteUser(email: string): Observable<UserModel> {
    return this.httpDelete<UserModel>(API.admin.byEmail(encodeURIComponent(email)));
  }

  public getUserPdp(email: string): Observable<Blob> {
    // Réponse `blob` : non couverte par les helpers typés `json`.
    return this.request('GET', `${this.baseUrl}${API.admin.pdp(encodeURIComponent(email))}`, null, 'blob');
  }

  public getAuditLogs(query: AuditLogQuery = {}): Observable<AuditLogPage> {
    // `method` est répété (multi-valeurs) -> `HttpParams.append`.
    let params = new HttpParams();
    if (query.userId != null) params = params.append('userId', query.userId);
    if (query.action) params = params.append('action', query.action);
    if (query.methods?.length) {
      for (const m of query.methods) params = params.append('method', m);
    }
    if (query.path) params = params.append('path', query.path);
    if (query.ip) params = params.append('ip', query.ip);
    if (query.status != null) params = params.append('status', query.status);
    if (query.from) params = params.append('from', query.from);
    if (query.to) params = params.append('to', query.to);
    params = params.append('limit', query.limit ?? 50);
    params = params.append('offset', query.offset ?? 0);

    return this.httpGet<AuditLogPage>(API.admin.auditLogs, params);
  }

  /** File de relecture ADMIN : contenu à relire + brouillons d'équipe. */
  public getModerationQueue(): Observable<AdminModerationQueue> {
    return this.httpGet<AdminModerationQueue>(API.admin.moderation);
  }

  /** Contenu (topics + commentaires) d'un utilisateur, plus récent d'abord, paginé. */
  public getUserContent(
    userId: number,
    page: number = 1,
    pageSize: number = 20
  ): Observable<UserContentPage> {
    return this.httpGet<UserContentPage>(API.admin.userContent(userId), { page, pageSize });
  }

  /** Soft-delete audité d'un contenu (topic ou commentaire). */
  public deleteContent(type: UserContentType, id: number): Observable<void> {
    return this.httpDelete<void>(API.admin.content(type, id));
  }
}
