import { inject, Injectable } from '@angular/core';
import { DOCUMENT, isPlatformBrowser } from '@angular/common';
import { HttpParams, HttpResponse } from '@angular/common/http';
import { AbstractRequestService } from '../abstract-request.service';
import { API } from '../api-endpoints';
import { UserModel } from '../../../models/user/user.model';
import { Role, Roles } from '../../../models/user/roles';
import { AuditLogPage, AuditLogQuery } from '../../../models/audit/audit-log.model';
import { AdminUsersFilters, PagedResult } from '../../../models/interface/paged';
import { AdminModerationQueue } from '../../../models/admin/admin-moderation.model';
import { UserContentPage, UserContentType } from '../../../models/admin/admin-user-content.model';
import {
  AdminConversationMessageItem,
  AdminUserConversationItem,
  AdminUserMediaPage,
  AdminUserMessagePage,
} from '../../../models/admin/admin-moderation.model';
import {
  StorageBrowseResponse,
  StorageImageItem,
  StorageStats,
} from '../../../models/admin/storage-stats.model';
import {
  AdminDistributions,
  AdminOverviewStats,
  AdminTraffic,
  ContentPoint,
  DailyCount,
  ReportsPoint,
} from '../../../models/admin/admin-stats.model';
import { Observable, of } from 'rxjs';
import { map } from 'rxjs/operators';

@Injectable({
  providedIn: 'root',
})
export class AdminRequest extends AbstractRequestService {

  private readonly document = inject(DOCUMENT);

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

  // --- Feature 20 : modération messages privés + médias (MODDER+) ---

  /** Messages privés envoyés par l'utilisateur, plus récent d'abord, paginés (consultation auditée). */
  public getUserMessages(
    userId: number,
    page: number = 1,
    pageSize: number = 20
  ): Observable<AdminUserMessagePage> {
    return this.httpGet<AdminUserMessagePage>(API.admin.userMessages(userId), { page, pageSize });
  }

  /** Toutes les images uploadées par l'utilisateur (forum, tuto, MP, avatar), paginées (consultation auditée). */
  public getUserMedia(
    userId: number,
    page: number = 1,
    pageSize: number = 20
  ): Observable<AdminUserMediaPage> {
    return this.httpGet<AdminUserMediaPage>(API.admin.userMedia(userId), { page, pageSize });
  }

  /**
   * Aperçu authentifié d'un média listé (vignettes de la fiche utilisateur) en `Blob` :
   * la diffusion statique des uploads n'est pas garantie en production, et l'endpoint
   * média de messagerie est réservé aux membres de la conversation. SSR : flux vide.
   */
  public getUserMediaFile(userId: number, path: string): Observable<Blob> {
    if (!isPlatformBrowser(this.platformId)) {
      return of(new Blob());
    }
    const params = new HttpParams().set('path', path);
    const url = `${this.baseUrl}${API.admin.userMediaFile(userId)}?${params.toString()}`;
    return this.http.get(url, { responseType: 'blob', withCredentials: true });
  }

  // --- FIX-3 : conversations privées d'un utilisateur (modération) ---

  /** Conversations de l'utilisateur (interlocuteur + dernier message), paginées (consultation auditée). */
  public getUserConversations(
    userId: number,
    page: number = 1,
    pageSize: number = 20
  ): Observable<PagedResult<AdminUserConversationItem>> {
    return this.httpGet<PagedResult<AdminUserConversationItem>>(
      API.admin.userConversations(userId),
      { page, pageSize }
    );
  }

  /** Messages d'une conversation (envoyés ET reçus), plus ancien d'abord, paginés (consultation auditée). */
  public getConversationMessages(
    userId: number,
    conversationId: number,
    page: number = 1,
    pageSize: number = 30
  ): Observable<PagedResult<AdminConversationMessageItem>> {
    return this.httpGet<PagedResult<AdminConversationMessageItem>>(
      API.admin.conversationMessages(userId, conversationId),
      { page, pageSize }
    );
  }

  // --- Feature 35/36 : tableau de bord analytique (admin/stats/*) ---

  /** Vue d'ensemble : compteurs + ratios de la plateforme. */
  public getStatsOverview(): Observable<AdminOverviewStats> {
    return this.httpGet<AdminOverviewStats>(API.admin.statsOverview);
  }

  /** Série journalière des inscriptions sur `days` jours glissants. */
  public getStatsSignups(days: number = 30): Observable<DailyCount[]> {
    return this.httpGet<DailyCount[]>(API.admin.statsSignups, { days });
  }

  /** Production de contenu (topics + commentaires) par jour sur `days` jours. */
  public getStatsContent(days: number = 14): Observable<ContentPoint[]> {
    return this.httpGet<ContentPoint[]>(API.admin.statsContent, { days });
  }

  /** Signalements ouverts vs résolus par jour sur `days` jours. */
  public getStatsReports(days: number = 14): Observable<ReportsPoint[]> {
    return this.httpGet<ReportsPoint[]>(API.admin.statsReports, { days });
  }

  /** Distributions de population : rôles, statuts, langues. */
  public getStatsDistributions(): Observable<AdminDistributions> {
    return this.httpGet<AdminDistributions>(API.admin.statsDistributions);
  }

  /** Trafic API : répartition par méthode HTTP + top endpoints sur `days` jours. */
  public getStatsTraffic(days: number = 30): Observable<AdminTraffic> {
    return this.httpGet<AdminTraffic>(API.admin.statsTraffic, { days });
  }

  // --- Feature 19 : poids wwwroot ---

  /** Statistiques d'occupation de wwwroot (mémoïsées côté serveur). */
  public getStorageStats(): Observable<StorageStats> {
    return this.httpGet<StorageStats>(API.admin.storage);
  }

  /** Force le recalcul (audité) puis renvoie l'instantané frais. */
  public recalculateStorage(): Observable<StorageStats> {
    return this.httpPost<StorageStats>(API.admin.storageRecalculate);
  }

  // --- FIX-4 : visualisation des images stockées ---

  /** Images d'un dossier de stockage (miniatures + plein format), tri date desc, paginées. */
  public getStorageImages(
    folder?: string,
    page: number = 1,
    pageSize: number = 24
  ): Observable<PagedResult<StorageImageItem>> {
    return this.httpGet<PagedResult<StorageImageItem>>(API.admin.storageImages, {
      folder: folder || undefined,
      page,
      pageSize,
    });
  }

  // --- Feature 38 : explorateur de fichiers wwwroot ---

  /**
   * Parcourt un répertoire de `wwwroot` (`path` vide = racine), trié et paginé.
   * `path` accepte le `relativePath` d'une entrée tel quel (séparateur '/').
   */
  public getStorageBrowse(
    path: string,
    sortBy: string = 'name',
    desc: boolean = false,
    page: number = 1,
    pageSize: number = 50,
  ): Observable<StorageBrowseResponse> {
    return this.httpGet<StorageBrowseResponse>(API.admin.storageBrowse, {
      path: path || '',
      sortBy,
      desc,
      page,
      pageSize,
    });
  }

  /**
   * Flux d'un fichier de `wwwroot` en `Blob` (streaming). `inline=true` demande un
   * aperçu (image / texte ≤ 512 KiB) ; sinon téléchargement. SSR : flux vide hors browser.
   */
  public getStorageFile(path: string, inline: boolean = false): Observable<Blob> {
    if (!isPlatformBrowser(this.platformId)) {
      return of(new Blob());
    }
    const params = new HttpParams().set('path', path).set('inline', inline);
    const url = `${this.baseUrl}${API.admin.storageFile}?${params.toString()}`;
    return this.http.get(url, { responseType: 'blob', withCredentials: true });
  }

  /**
   * Télécharge un fichier de `wwwroot` (browser only) et déclenche la sauvegarde
   * via `<a download>`. Libère l'objectURL après le clic.
   */
  public downloadStorageFile(path: string, filename: string): Observable<void> {
    if (!isPlatformBrowser(this.platformId)) {
      return of(void 0);
    }
    return this.getStorageFile(path, false).pipe(
      map((blob) => this.triggerDownload(blob, filename)),
    );
  }

  // --- Feature 17 : téléchargement des logs ---

  /**
   * Télécharge l'archive ZIP des logs sur la période (browser only) et déclenche
   * la sauvegarde via `<a download>`. Le nom provient de `Content-Disposition`.
   */
  public downloadLogs(from?: string, to?: string): Observable<void> {
    if (!isPlatformBrowser(this.platformId)) {
      return of(void 0);
    }

    let params = new HttpParams();
    if (from) params = params.append('from', from);
    if (to) params = params.append('to', to);
    const qs = params.toString();
    const url = `${this.baseUrl}${API.admin.logsDownload}${qs ? `?${qs}` : ''}`;

    return this.http
      .get(url, { observe: 'response', responseType: 'blob', withCredentials: true })
      .pipe(
        map((response: HttpResponse<Blob>) => {
          const blob = response.body;
          if (!blob) return;
          const filename =
            this.filenameFromDisposition(response.headers.get('Content-Disposition')) ??
            `logs-${new Date().toISOString().slice(0, 10)}.zip`;
          this.triggerDownload(blob, filename);
        }),
      );
  }

  private filenameFromDisposition(header: string | null): string | null {
    if (!header) return null;
    const utf8 = /filename\*=(?:UTF-8'')?([^;]+)/i.exec(header);
    if (utf8?.[1]) {
      try {
        return decodeURIComponent(utf8[1].trim().replace(/^"|"$/g, ''));
      } catch {
        // fallback ASCII ci-dessous
      }
    }
    const ascii = /filename="?([^";]+)"?/i.exec(header);
    return ascii?.[1]?.trim() ?? null;
  }

  private triggerDownload(blob: Blob, filename: string): void {
    const objectUrl = URL.createObjectURL(blob);
    const anchor = this.document.createElement('a');
    anchor.href = objectUrl;
    anchor.download = filename;
    anchor.rel = 'noopener';
    this.document.body.appendChild(anchor);
    anchor.click();
    anchor.remove();
    URL.revokeObjectURL(objectUrl);
  }
}
