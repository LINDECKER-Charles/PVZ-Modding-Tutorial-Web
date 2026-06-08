import { Injectable } from '@angular/core';
import { AbstractRequestService } from '../abstract-request.service';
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

  private url = this.baseUrl + '/admin';
  private auditLogsUrl = this.baseUrl + '/admin/audit-logs';

  public getUsers(
    limit: number = 20,
    offset: number = 0,
    filters: AdminUsersFilters = {}
  ): Observable<PagedResult<UserModel>> {
    const params: string[] = [`limit=${limit}`, `offset=${offset}`];
    if (filters.search?.trim()) params.push(`search=${encodeURIComponent(filters.search.trim())}`);
    if (filters.role) params.push(`role=${encodeURIComponent(filters.role)}`);
    if (filters.verified != null) params.push(`verified=${filters.verified}`);

    return this.request<PagedResult<UserModel>>('GET', `${this.url}?${params.join('&')}`);
  }

  public getUser(email: string): Observable<UserModel> {
    return this.request<UserModel>('GET', `${this.url}/${encodeURIComponent(email)}`);
  }

  public updateUserRole(email: string, role: Role): Observable<{ message: string; role: string }> {
    return this.request<{ message: string; role: string }>(
      'PATCH',
      `${this.url}/${encodeURIComponent(email)}/role`,
      { role }
    );
  }

  public banUser(email: string, ban: boolean = true): Observable<{ message: string; role: string }> {
    return this.updateUserRole(email, ban ? Roles.Banned : Roles.User);
  }

  public deleteUser(email: string): Observable<UserModel> {
    return this.request<UserModel>('DELETE', `${this.url}/${encodeURIComponent(email)}`);
  }

  public getUserPdp(email: string): Observable<Blob> {
    return this.request('GET', `${this.url}/pdp/${encodeURIComponent(email)}`, null, 'blob');
  }

  public getAuditLogs(query: AuditLogQuery = {}): Observable<AuditLogPage> {
    const params: string[] = [];
    if (query.userId != null) params.push(`userId=${query.userId}`);
    if (query.action) params.push(`action=${encodeURIComponent(query.action)}`);
    if (query.methods?.length) {
      for (const m of query.methods) params.push(`method=${encodeURIComponent(m)}`);
    }
    if (query.path) params.push(`path=${encodeURIComponent(query.path)}`);
    if (query.ip) params.push(`ip=${encodeURIComponent(query.ip)}`);
    if (query.status != null) params.push(`status=${query.status}`);
    if (query.from) params.push(`from=${encodeURIComponent(query.from)}`);
    if (query.to) params.push(`to=${encodeURIComponent(query.to)}`);
    params.push(`limit=${query.limit ?? 50}`);
    params.push(`offset=${query.offset ?? 0}`);

    return this.request<AuditLogPage>('GET', `${this.auditLogsUrl}?${params.join('&')}`);
  }

  /** File de relecture ADMIN : contenu à relire + brouillons d'équipe. */
  public getModerationQueue(): Observable<AdminModerationQueue> {
    return this.request<AdminModerationQueue>('GET', `${this.url}/moderation`);
  }

  /** Contenu (topics + commentaires) d'un utilisateur, plus récent d'abord, paginé. */
  public getUserContent(
    userId: number,
    page: number = 1,
    pageSize: number = 20
  ): Observable<UserContentPage> {
    const params = `page=${page}&pageSize=${pageSize}`;
    return this.request<UserContentPage>('GET', `${this.url}/users/${userId}/content?${params}`);
  }

  /** Soft-delete audité d'un contenu (topic ou commentaire). */
  public deleteContent(type: UserContentType, id: number): Observable<void> {
    return this.request<void>('DELETE', `${this.url}/content/${type}/${id}`);
  }
}
